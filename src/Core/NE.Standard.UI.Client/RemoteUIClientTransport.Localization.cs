using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR.Client;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Compiled.Indexes;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Serialization;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Transport;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Client;

public sealed partial class RemoteUIClientTransport
{
    private const int MaxTranslateKeysPerCall = 256;
    private const int MaxTranslateKeyLength = 512;

    private async Task FetchWordsAsync(string href, string language, CancellationToken cancellationToken)
    {
        var version = ExtractQueryVersion(href);
        if (version is not null && _session.TryGetCachedWords(language, version, out CachedRemoteWordTable? cached))
        {
            _translator.LoadCachedWords(cached);
        }
        else
        {
            using HttpResponseMessage response = await _session.HttpClient
                .GetAsync(RequireFrameworkPath(href), cancellationToken)
                .ConfigureAwait(false);

            _ = response.EnsureSuccessStatusCode();

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument doc = JsonDocument.Parse(bytes);
            CachedRemoteWordTable parsed = RemoteClientTranslator.ParseWords(doc.RootElement, _translator.DefaultLanguage, version);
            _session.CacheWords(parsed);
            _translator.LoadCachedWords(parsed);
        }

        await PrefetchViewWordsAsync(LanguageFor(_translator, language), cancellationToken).ConfigureAwait(false);
    }

    private static string? ExtractQueryVersion(string href)
    {
        var marker = href.IndexOf("?v=", StringComparison.Ordinal);
        if (marker < 0)
            return null;

        var start = marker + 3;
        var amp = href.AsSpan(start).IndexOf('&');
        var version = amp < 0 ? href[start..] : href.Substring(start, amp);
        return version.Length > 0 ? version : null;
    }

    private async Task PrefetchViewWordsAsync(string language, CancellationToken cancellationToken)
    {
        HashSet<string>? candidates = CollectViewWordCandidates(language);
        if (candidates is { Count: > 0 })
            await FetchMissingWordsCoreAsync(language, candidates, cancellationToken).ConfigureAwait(false);
    }

    private HashSet<string>? CollectViewWordCandidates(string language)
    {
        if (!_translator.NeedsRemoteLookup(language))
            return null;

        HashSet<string> candidates = [with(StringComparer.Ordinal)];
        CollectPhraseOrPlainKey(View.Title, plainAllowed: true, language, candidates);

        if (View.TitleArguments is not null)
        {
            foreach (var arg in View.TitleArguments.Values)
                CollectValueWordKeys(arg, plainAllowed: false, language, candidates, depth: 0);
        }

        foreach (CompiledDialog dialog in View.Dialogs)
            CollectValueWordKeys(dialog.AccessibleName, plainAllowed: true, language, candidates, depth: 0);

        foreach (UIComponentState state in View.State.All)
        {
            foreach (CompiledUIPropertyValue slot in state.All)
            {
                if (!slot.IsBind && slot.Value is not null)
                    CollectValueWordKeys(slot.Value, slot.IsTranslatable && !slot.IsContent, language, candidates, depth: 0);
            }
        }

        foreach (CompiledUIValidationRule rule in View.Validations.All)
            CollectValueWordKeys(rule.Message, plainAllowed: true, language, candidates, depth: 0);

        foreach (CompiledUIInteraction interaction in View.Interactions.All)
            CollectEffectWordKeys(interaction.Effect, language, candidates);

        return candidates;
    }

    private async Task PrefetchChangeSetWordsAsync(ServerChangeSet changes, CancellationToken cancellationToken)
    {
        var language = LanguageFor(_translator, Language);
        if (!_translator.NeedsRemoteLookup(language))
            return;

        HashSet<string> candidates = [with(StringComparer.Ordinal)];
        for (var i = 0; i < changes.Updates.Length; i++)
        {
            switch (changes.Updates[i])
            {
                case ServerValueUIUpdate valueUpdate:
                    var translatable = !valueUpdate.Content
                        && View.State.TryGetValue(valueUpdate.Address.Component.Id, valueUpdate.Address.Property, out CompiledUIPropertyValue? compiled)
                        && compiled.IsTranslatable
                        && !compiled.IsContent;
                    CollectValueWordKeys(valueUpdate.Value, translatable, language, candidates, depth: 0);
                    break;

                case ServerValidationUIUpdate validationUpdate:
                    CollectValueWordKeys(validationUpdate.Message, !validationUpdate.Content, language, candidates, depth: 0);
                    break;

                case ServerCollectionChangeUIUpdate collectionUpdate:
                    for (var j = 0; j < collectionUpdate.Items.Length; j++)
                        CollectValueWordKeys(collectionUpdate.Items[j].Item, plainAllowed: true, language, candidates, depth: 0);
                    break;

                default:
                    break;
            }
        }

        await FlushQueuedWordRequestsIntoAsync(language, candidates, cancellationToken).ConfigureAwait(false);
    }

    private async Task PrefetchEffectsWordsAsync(List<ClientEffect> effects, CancellationToken cancellationToken)
    {
        var language = LanguageFor(_translator, Language);
        if (!_translator.NeedsRemoteLookup(language))
            return;

        HashSet<string> candidates = [with(StringComparer.Ordinal)];
        for (var i = 0; i < effects.Count; i++)
            CollectEffectWordKeys(effects[i], language, candidates);

        await FlushQueuedWordRequestsIntoAsync(language, candidates, cancellationToken).ConfigureAwait(false);
    }

    private void CollectEffectWordKeys(ClientEffect? effect, string language, HashSet<string> candidates)
    {
        switch (effect)
        {
            case ShowNotificationEffect toast:
                CollectValueWordKeys(toast.Message, plainAllowed: true, language, candidates, depth: 0);
                CollectValueWordKeys(toast.Action?.Title, plainAllowed: true, language, candidates, depth: 0);
                break;

            case CopyToClipboardEffect { Message: { } copyMessage }:
                CollectValueWordKeys(copyMessage, plainAllowed: true, language, candidates, depth: 0);
                break;

            case RequestNotificationPermissionEffect { DeniedMessage: { } deniedMessage }:
                CollectValueWordKeys(deniedMessage, plainAllowed: true, language, candidates, depth: 0);
                break;

            case ShowSystemNotificationEffect systemToast:
                CollectValueWordKeys(systemToast.Title, plainAllowed: true, language, candidates, depth: 0);
                CollectValueWordKeys(systemToast.Body, plainAllowed: true, language, candidates, depth: 0);
                CollectValueWordKeys(systemToast.Action?.Title, plainAllowed: true, language, candidates, depth: 0);
                CollectValueWordKeys(systemToast.AddressTitle, plainAllowed: true, language, candidates, depth: 0);
                break;

            case AnnounceEffect announce:
                CollectValueWordKeys(announce.Message, plainAllowed: true, language, candidates, depth: 0);
                break;

            default:
                break;
        }
    }

    private async Task FlushQueuedWordRequestsAsync(CancellationToken cancellationToken)
    {
        foreach ((var language, HashSet<string> queued) in _translator.TakeQueuedRequests())
            await FetchMissingWordsCoreAsync(language, queued, cancellationToken).ConfigureAwait(false);
    }

    private async Task FlushQueuedWordRequestsIntoAsync(string language, HashSet<string> candidates, CancellationToken cancellationToken)
    {
        foreach ((var queuedLang, HashSet<string> queued) in _translator.TakeQueuedRequests())
        {
            if (string.Equals(queuedLang, language, StringComparison.Ordinal))
                candidates.UnionWith(queued);
            else
                await FetchMissingWordsCoreAsync(queuedLang, queued, cancellationToken).ConfigureAwait(false);
        }

        await FetchMissingWordsCoreAsync(language, candidates, cancellationToken).ConfigureAwait(false);
    }

    private void CollectValueWordKeys(object? value, bool plainAllowed, string language, HashSet<string> candidates, int depth)
    {
        if (value is null || depth > 5)
            return;

        switch (value)
        {
            case string text:
                if (plainAllowed)
                    CollectPhraseOrPlainKey(text, plainAllowed: true, language, candidates);
                return;

            case UIPhrase { IsText: true } authorText:
                if (plainAllowed)
                    CollectPhraseOrPlainKey(authorText.Key, plainAllowed: true, language, candidates);
                return;

            case UIPhrase phrase:
                CollectPhraseOrPlainKey(phrase.Key, plainAllowed: false, language, candidates);
                if (phrase.Arguments is not null)
                {
                    foreach (var arg in phrase.Arguments.Values)
                        CollectValueWordKeys(arg, plainAllowed: true, language, candidates, depth + 1);
                }

                return;

            case UIValidationMessage validationMessage:
                CollectValueWordKeys(validationMessage.Message, plainAllowed: true, language, candidates, depth + 1);
                return;

            case IReadOnlyDictionary<string, object?> dict:
                if ((dict.ContainsKey("key") || dict.ContainsKey("text"))
                    && dict.Count <= 2
                    && CompiledViewWireSerializer.CoerceWireValue(typeof(UIPhrase), dict) is UIPhrase coerced)
                {
                    CollectValueWordKeys(coerced, plainAllowed, language, candidates, depth + 1);
                    return;
                }

                var itemContent = (dict.TryGetValue("isContent", out var icLower) && icLower is true)
                    || (dict.TryGetValue("IsContent", out var icUpper) && icUpper is true);

                foreach (var entry in dict.Values)
                    CollectValueWordKeys(entry, plainAllowed && !itemContent, language, candidates, depth + 1);
                return;

            case IEnumerable sequence:
                foreach (var element in sequence)
                    CollectValueWordKeys(element, plainAllowed, language, candidates, depth + 1);
                return;

            default:
                return;
        }
    }

    private void CollectPhraseOrPlainKey(string? key, bool plainAllowed, string language, HashSet<string> candidates)
    {
        if (_translator.ShouldAskServer(language, key, plain: plainAllowed))
            _ = candidates.Add(key);
    }

    private async Task FetchMissingWordsCoreAsync(string language, HashSet<string> candidates, CancellationToken cancellationToken)
    {
        if (candidates.Count == 0 || _closed)
            return;

        List<string> toAsk = _translator.ClaimUnasked(language, candidates);
        if (toAsk.Count == 0)
            return;

        for (var offset = 0; offset < toAsk.Count; offset += MaxTranslateKeysPerCall)
        {
            var count = Math.Min(MaxTranslateKeysPerCall, toAsk.Count - offset);
            var batch = toAsk.GetRange(offset, count).ToArray();
            UIHubTranslateResult answer = await _hub.InvokeAsync<UIHubTranslateResult>(
                "TranslateAsync",
                new UIHubTranslateRequest
                {
                    Language = language,
                    Keys = batch
                },
                cancellationToken
            ).ConfigureAwait(false);

            _translator.MergeTranslations(answer.Language, answer.Words);
        }
    }

    private sealed class RemoteClientTranslator : ITranslator
    {
        private readonly ConcurrentDictionary<string, LoadedWordTable> _tables = new(StringComparer.Ordinal);
        private readonly List<string> _languages = [];
        private readonly HashSet<string> _languageSet = [with(StringComparer.Ordinal)];
        private readonly Dictionary<string, HashSet<string>> _queuedRequests = [with(StringComparer.Ordinal)];
        private readonly Lock _sync = new();

        public RemoteClientTranslator(string defaultLanguage, IEnumerable<string> languages)
        {
            DefaultLanguage = defaultLanguage;
            AddLanguage(defaultLanguage);
            foreach (var lang in languages)
                AddLanguage(lang);
        }

        public string DefaultLanguage { get; }

        public IReadOnlyList<string> Languages
        {
            get
            {
                lock (_sync)
                    return [.. _languages];
            }
        }

        public bool HasLanguage(string language)
        {
            lock (_sync)
                return _languageSet.Contains(language);
        }

        public UIWordTable ListWords(string language)
            => _tables.TryGetValue(language, out LoadedWordTable? table)
                ? new UIWordTable(new Dictionary<string, string>(table.Words, StringComparer.Ordinal), table.Complete, table.Prefixes)
                : UIWordTable.Unlisted;

        private void AddLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return;

            lock (_sync)
            {
                if (_languageSet.Add(language))
                    _languages.Add(language);
            }
        }

        public static CachedRemoteWordTable ParseWords(JsonElement root, string defaultLanguage, string? version)
        {
            var lang = root.TryGetProperty("language", out JsonElement langEl) ? langEl.GetString() ?? defaultLanguage : defaultLanguage;
            var complete = !root.TryGetProperty("complete", out JsonElement compEl) || compEl.ValueKind != JsonValueKind.False;
            var report = root.TryGetProperty("report", out JsonElement repEl) && repEl.ValueKind == JsonValueKind.True;
            var prefixes = root.TryGetProperty("prefixes", out JsonElement prefEl) && prefEl.ValueKind == JsonValueKind.Array
                ? ReadStringArray(prefEl)
                : [];

            Dictionary<string, string> words = [with(StringComparer.Ordinal)];
            if (root.TryGetProperty("words", out JsonElement wordsEl) && wordsEl.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in wordsEl.EnumerateObject())
                {
                    if (prop.Value.GetString() is { } val)
                        words[prop.Name] = val;
                }
            }

            return new CachedRemoteWordTable(lang, version ?? string.Empty, words.ToFrozenDictionary(StringComparer.Ordinal), complete, prefixes, report);
        }

        public void LoadCachedWords(CachedRemoteWordTable cached)
        {
            ConcurrentDictionary<string, string> words = new(cached.Words, StringComparer.Ordinal);
            _tables[cached.Language] = new LoadedWordTable(words, cached.Complete, cached.Prefixes, cached.ReportMissing);
            AddLanguage(cached.Language);
        }

        private static string[] ReadStringArray(JsonElement arrayElement)
        {
            List<string> items = [with(arrayElement.GetArrayLength())];
            foreach (JsonElement item in arrayElement.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { } text)
                    items.Add(text);
            }

            return [.. items];
        }

        public bool NeedsRemoteLookup(string language)
            => _tables.TryGetValue(language, out LoadedWordTable? table) && (!table.Complete || table.ReportMissing);

        public bool ShouldAskServer(string language, [NotNullWhen(true)] string? key, bool plain)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > MaxTranslateKeyLength)
                return false;

            if (!_tables.TryGetValue(language, out LoadedWordTable? table))
                return false;

            if (plain && !HasKeyPrefix(table.Prefixes, key))
                return false;

            if (table.Words.ContainsKey(key) || table.Asked.ContainsKey(key))
                return false;

            return !table.Complete || (table.ReportMissing && table.Prefixes.Length > 0 && HasKeyPrefix(table.Prefixes, key));
        }

        public List<string> ClaimUnasked(string language, IEnumerable<string> candidates)
        {
            List<string> claimed = [];
            if (!_tables.TryGetValue(language, out LoadedWordTable? table))
                return claimed;

            foreach (var key in candidates)
            {
                if (!table.Words.ContainsKey(key) && table.Asked.TryAdd(key, 0))
                    claimed.Add(key);
            }

            return claimed;
        }

        public void MergeTranslations(string language, IReadOnlyDictionary<string, string> words)
        {
            if (!_tables.TryGetValue(language, out LoadedWordTable? table))
                return;

            foreach (KeyValuePair<string, string> entry in words)
                table.Words[entry.Key] = entry.Value;
        }

        public List<(string Language, HashSet<string> Keys)> TakeQueuedRequests()
        {
            lock (_sync)
            {
                if (_queuedRequests.Count == 0)
                    return [];

                List<(string, HashSet<string>)> taken = [with(_queuedRequests.Count)];
                foreach (KeyValuePair<string, HashSet<string>> entry in _queuedRequests)
                    taken.Add((entry.Key, entry.Value));

                _queuedRequests.Clear();
                return taken;
            }
        }

        public string? Translate(string language, string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return key;

            var targetLanguage = HasLanguage(language) ? language : DefaultLanguage;
            if (_tables.TryGetValue(targetLanguage, out LoadedWordTable? table) && !HasKeyPrefix(table.Prefixes, key))
                return key;

            return LookupKey(targetLanguage, key, probe: false) ?? key;
        }

        public bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? words)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                words = null;
                return false;
            }

            var targetLanguage = HasLanguage(language) ? language : DefaultLanguage;
            words = LookupKey(targetLanguage, key, probe: true);
            return words is not null;
        }

        public string? Translate(string language, string? key, IReadOnlyDictionary<string, object?>? arguments)
        {
            if (string.IsNullOrWhiteSpace(key))
                return key;

            var targetLanguage = HasLanguage(language) ? language : DefaultLanguage;
            var template = UIWords.TryReadCount(arguments, out var count)
                ? LookupPlural(targetLanguage, key, count)
                : LookupKey(targetLanguage, key, probe: false) ?? key;

            return UIWords.Format(
                template,
                arguments,
                nested => (nested.IsText ? Translate(targetLanguage, nested.Key) : Translate(targetLanguage, nested.Key, nested.Arguments)) ?? nested.Key
            );
        }

        private string LookupPlural(string language, string key, double count)
        {
            var form = UIPluralRules.FormKey(key, UIPluralRules.Select(language, count));
            if (LookupKey(language, form, probe: true) is { } exact)
                return exact;

            var other = UIPluralRules.FormKey(key, UIPluralCategory.Other);
            if (LookupKey(language, other, probe: true) is { } fallbackOther)
                return fallbackOther;

            return LookupKey(language, key, probe: false) ?? key;
        }

        private string? LookupKey(string language, string key, bool probe)
        {
            if (_tables.TryGetValue(language, out LoadedWordTable? table))
            {
                if (table.Words.TryGetValue(key, out var translated))
                    return translated;

                if (!probe && ShouldAskServer(language, key, plain: false))
                    QueueKey(language, key);
            }

            if (!string.Equals(language, DefaultLanguage, StringComparison.Ordinal)
                && _tables.TryGetValue(DefaultLanguage, out LoadedWordTable? fallback)
                && fallback.Words.TryGetValue(key, out var fallbackTranslated))
            {
                return fallbackTranslated;
            }

            return null;
        }

        private void QueueKey(string language, string key)
        {
            lock (_sync)
            {
                if (!_queuedRequests.TryGetValue(language, out HashSet<string>? set))
                {
                    set = [with(StringComparer.Ordinal)];
                    _queuedRequests[language] = set;
                }

                _ = set.Add(key);
            }
        }

        private static bool HasKeyPrefix(string[] prefixes, string value)
        {
            if (prefixes.Length == 0)
                return true;

            for (var i = 0; i < prefixes.Length; i++)
            {
                if (value.StartsWith(prefixes[i], StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private sealed record LoadedWordTable(
            ConcurrentDictionary<string, string> Words,
            bool Complete,
            string[] Prefixes,
            bool ReportMissing)
        {
            public ConcurrentDictionary<string, byte> Asked { get; } = new(StringComparer.Ordinal);
        }
    }
}

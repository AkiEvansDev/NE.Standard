using DemoApp.Controllers.Screens;
using DemoApp.Views.Base;

namespace DemoApp.Views.Screens;

/// <summary>
/// Settings the way they are actually edited: no submit button anywhere. Filled fields save as the viewer leaves them,
/// switches on the flip, the security rows in place, and the danger zone is unlocked by typing the account's name.
/// </summary>
internal sealed class WorkspaceSettingsView : DemoScreenView, IUIViewDefinition
{
    private const string QuietHoursId = "settings-quiet-hours";
    private const string DeleteConfirmationId = "settings-delete-confirmation";

    // Real forms to the browser, apart: the security card's password is no login of the display name's.
    private const string ProfileFormId = "settings-profile";
    private const string SecurityFormId = "settings-security";

    public static string ViewKey => "demo.screens.settings";

    protected override string ComponentRoute => "/screens/settings";
    protected override string Header => "demo.screens.settings.header";
    protected override string HeaderDescription => "demo.screens.settings.description";

    protected override IVisualComponent CreateScreen()
        => UIPage.Column(UIColumnWidth.Reading, UILayout.Stack(24, CreateProfile(), CreateDisplay(), CreateNotifications(), CreateSecurity(), CreateDangerZone()))
            .SetPadding(UIThickness.All(0, 8, 0, 0))
            .SetPlacement(1, 1, 24, 1);

    /// <summary>Filled fields, each committing on blur through the same command; the note under the card names the save.</summary>
    /// <remarks>Filled, as a long form whose fields stack is, and as the danger zone's one field beside its button is.</remarks>
    private static CardComponent CreateProfile()
        => UICard.Create("Profile", "How you appear to the rest of the staff.", UILayout.Stack(16,
            new ImageInputComponent()
                .SetTitle("Picture")
                .SetVariant(UIImageInputVariant.Avatar)
                .SetPlaceholderIcon(DemoIcons.Outline(DemoIcons.UserRound))
                .SetFormId(ProfileFormId)
                .BindValue<WorkspaceSettingsController>(static x => x.Avatar)
                .BindSelectionId<WorkspaceSettingsController>(static x => x.AvatarSelectionId)
                .OnChange(nameof(WorkspaceSettingsController.SaveProfile)),
            new TextInputComponent()
                .SetTitle("Display name")
                .SetFormId(ProfileFormId)
                .BindValue<WorkspaceSettingsController>(static x => x.DisplayName)
                .OnChange(nameof(WorkspaceSettingsController.SaveProfile)),
            UIForm.Field(new TextAreaComponent()
                .SetTitle("About you")
                .SetRows(2)
                .SetMaxLength(160)
                .SetFormId(ProfileFormId)
                .BindValue<WorkspaceSettingsController>(static x => x.Bio)
                .OnChange(nameof(WorkspaceSettingsController.SaveProfile)),
                "A line under your name, a hundred and sixty characters at most."),
            new SelectComponent()
                .SetTitle("Time zone")
                .SetFormId(ProfileFormId)
                .SetOptions(
                [
                    new OptionItem { Id = "europe-amsterdam", Title = "Amsterdam (UTC+2)" },
                    new OptionItem { Id = "europe-stockholm", Title = "Stockholm (UTC+2)" },
                    new OptionItem { Id = "america-ashburn", Title = "Ashburn (UTC−4)" },
                    new OptionItem { Id = "asia-singapore", Title = "Singapore (UTC+8)" }
                ])
                .BindValue<WorkspaceSettingsController>(static x => x.TimeZone)
                .OnChange(nameof(WorkspaceSettingsController.SaveProfile)),
            UIText.Note().BindDescription<WorkspaceSettingsController>(static x => x.ProfileNote)
        ), DemoIcons.Outline(DemoIcons.UserRound));

    /// <summary>
    /// The page's own settings as fields: the theme and the language switchers drawn as a form's, which switch the page in place and
    /// need no command, no binding and no save.
    /// </summary>
    private static CardComponent CreateDisplay()
        => UICard.Create("Display", "How these pages look to you, on this device and the next.", UILayout.Stack(14,
            UIForm.Row(
                UIForm.Field(new ThemeSwitcherComponent().AsField(), "System follows the device, light or dark as it is set."),
                UIForm.Field(new LanguageSwitcherComponent().AsField(), "The page is rewritten in place; nothing typed is lost."),
                UIForm.Field(
                    new ColorInputComponent()
                        .AsSwatch()
                        .SetTitle("Workspace swatch")
                        .BindValue<WorkspaceSettingsController>(static x => x.BrandSwatch)
                        .OnChange(nameof(WorkspaceSettingsController.SaveDisplay)),
                    "Accent mark for workspace notifications."
                )
            ),
            UIText.Note().BindDescription<WorkspaceSettingsController>(static x => x.DisplayNote)
        ), DemoIcons.Outline(DemoIcons.LightMode));

    /// <summary>A list of switches, a choice made across, subscribed regions, and a change-freeze date window.</summary>
    private static CardComponent CreateNotifications()
        => UICard.Create("Notifications", "What reaches your mail, which regions page you, and when it stays quiet.", UILayout.Stack(16,
            CreateSwitch("Mentions", "Every time someone writes your name.", nameof(WorkspaceSettingsController.MentionMail)),
            CreateSwitch("The daily digest", "One mail with everything you missed.", nameof(WorkspaceSettingsController.DigestMail)),
            CreateSwitch("Deploys", "A release out, or rolled back.", nameof(WorkspaceSettingsController.DeployMail)),
            new MultiSelectComponent()
                .SetTitle("Alert regions")
                .SetAppearance(UIInputAppearance.Filled)
                .SetVariant(UIMultiSelectVariant.Badges)
                .SetOptions(
                [
                    new OptionItem { Id = "eu-west", Title = "eu-west", BadgeColor = UIThemeColor.Info },
                    new OptionItem { Id = "eu-north", Title = "eu-north", BadgeColor = UIThemeColor.Success },
                    new OptionItem { Id = "us-east", Title = "us-east", BadgeColor = UIThemeColor.Primary },
                    new OptionItem { Id = "ap-south", Title = "ap-south", BadgeColor = UIThemeColor.Warning }
                ])
                .BindValue<WorkspaceSettingsController>(static x => x.AlertRegions)
                .OnChange(nameof(WorkspaceSettingsController.SaveNotifications)),
            new RadioGroupComponent()
                .SetTitle("Send the digest")
                .SetOrientation(UIOrientation.Horizontal)
                .SetOptions(
                [
                    new OptionItem { Id = "instantly", Title = "As it happens" },
                    new OptionItem { Id = "hourly", Title = "Hourly" },
                    new OptionItem { Id = "daily", Title = "Once a day" }
                ])
                .BindValue<WorkspaceSettingsController>(static x => x.Digest)
                .OnChange(nameof(WorkspaceSettingsController.SaveNotifications)),
            CreateSwitch("Quiet hours", "Nothing is sent between the two times.", nameof(WorkspaceSettingsController.QuietHours), QuietHoursId),
            UIForm.Row(
                new TimeInputComponent()
                    .SetTitle("From")
                    .BindValue<WorkspaceSettingsController>(static x => x.QuietFrom)
                    .OnChange(nameof(WorkspaceSettingsController.SaveNotifications)),
                new TimeInputComponent()
                    .SetTitle("Until")
                    .BindValue<WorkspaceSettingsController>(static x => x.QuietUntil)
                    .OnChange(nameof(WorkspaceSettingsController.SaveNotifications))
            )
            .ShownWhen(QuietHoursId),
            UIPage.Fold("Scheduled change-freeze window", false,
                new DateInputComponent()
                    .SetTitle("Freeze period")
                    .SetAppearance(UIInputAppearance.Filled)
                    .SetIsRange()
                    .BindValue<WorkspaceSettingsController>(static x => x.FreezeStart)
                    .BindEndValue<WorkspaceSettingsController>(static x => x.FreezeEnd)
                    .OnChange(nameof(WorkspaceSettingsController.SaveNotifications))
            ),
            UIText.Note().BindDescription<WorkspaceSettingsController>(static x => x.NotificationsNote)
        ), DemoIcons.Outline(DemoIcons.Bell));

    private static SwitchComponent CreateSwitch(string title, string description, string path, string? id = null)
        => new SwitchComponent(id)
            .SetTitle(title)
            .SetDescription(description)
            .SetDescriptionColor(UIThemeColor.Muted)
            .BindValue(path)
            .OnChange(nameof(WorkspaceSettingsController.SaveNotifications));

    /// <summary>Rows edited in place — the pencil opens one, Save hands the draft back by the row's id — and one line with a press.</summary>
    private static CardComponent CreateSecurity()
        => UICard.Create("Security", "What you sign in with, and where you are signed in.", UILayout.Stack(12,
            new KeyValueActionComponent()
                .SetRowHoverable(true)
                .SetBorderThickness(UIThickness.Uniform(0))
                .BindItems<WorkspaceSettingsController>(static x => x.SecurityRows)
                .SetValueInputTemplate(new TextInputComponent())
                .AddValueInputTemplate("password", new TextInputComponent()
                    .SetType(UITextInputType.Password)
                    .SetAutocomplete(UIAutocomplete.NewPassword)
                    .SetFormId(SecurityFormId)
                    .SetPlaceholder("A new password")
                )
                .AddValueInputTemplate("two-factor", new SelectComponent()
                    .SetOptions([new OptionItem { Id = "On", Title = "On" }, new OptionItem { Id = "Off", Title = "Off" }])
                )
                .EnableEditing(nameof(WorkspaceSettingsController.SaveRow), nameof(WorkspaceSettingsController.OpenRow)),
            new SeparatorComponent(),
            UILayout.Ends(
                UIText.Body("Signed-in devices").BindDescription<WorkspaceSettingsController>(static x => x.DevicesLine).SetDescriptionColor(UIThemeColor.Muted).SetWrapMode(UITextWrapMode.Wrap),
                UIButtons.Ghost("Sign out the others").OnClick(nameof(WorkspaceSettingsController.SignOutOthers))
            )
        ), DemoIcons.Outline(DemoIcons.Lock));

    /// <summary>The button is disabled until the typed name matches — compared in the browser, so nothing is sent until it does.</summary>
    private static CardComponent CreateDangerZone()
        => UICard.Create("Danger zone", "The one thing on this page that cannot be undone.", UILayout.Stack(16,
            UIMessage.Warning(null, $"Deleting **{WorkspaceSettingsController.AccountName}** removes every server, bucket and invoice in it, for good."),
            UIText.Paragraph("Type the account's name to unlock the button."),
            UIForm.Row(
                new TextInputComponent(DeleteConfirmationId)
                    .SetAppearance(UIInputAppearance.Filled)
                    .SetPlaceholder(WorkspaceSettingsController.AccountName)
                    .SetTrimInput()
                    .SetDebounceMilliseconds(150)
                    .BindValue<WorkspaceSettingsController>(static x => x.DeleteConfirmation),
                UIButtons.Danger("Delete account", DemoIcons.Outline(DemoIcons.Alert))
                    .SetHorizontalAlignment(UIAlignment.Start)
                    .EnabledWhen(DeleteConfirmationId, WorkspaceSettingsController.AccountName)
                    .OnClick(nameof(WorkspaceSettingsController.DeleteAccount))
            )
        ), DemoIcons.Outline(DemoIcons.Alert));
}

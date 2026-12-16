using System.Buffers;
using System.IO;
using System.IO.Pipelines;
using System.Text;
using System.Threading.Tasks;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Html;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>The writer a page streams into its response through: every character lands, as UTF-8, whatever size the writes.</summary>
public sealed class WebPipeTextWriterTests
{
    [Fact]
    public async Task EveryWriteReachesThePipeAsUtf8()
    {
        Pipe pipe = new();
        StringBuilder expected = new();

        using (WebPipeTextWriter writer = new(pipe.Writer))
        {
            Write(writer, expected, "<p>Привет</p>");

            // A surrogate pair split across two writes, and a run longer than the writer's own buffer.
            Write(writer, expected, '\uD83D');
            Write(writer, expected, '\uDE00');
            Write(writer, expected, new string('ж', 5000));
            Write(writer, expected, "😀 end");

            writer.Complete();

            Assert.Equal(expected.Length, writer.Length);
        }

        await pipe.Writer.CompleteAsync();

        ReadResult read = await pipe.Reader.ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected.ToString(), Encoding.UTF8.GetString(read.Buffer.ToArray()));
    }

    [Fact]
    public async Task MarkupAlreadyUtf8LandsBetweenTheTextAroundIt()
    {
        Pipe pipe = new();
        StringBuilder expected = new();
        const string Page = "<main>Привет 😀</main>";

        using (WebPipeTextWriter writer = new(pipe.Writer))
        {
            Write(writer, expected, "<body>");

            new Utf8HtmlContent(Encoding.UTF8.GetBytes(Page)).WriteTo(writer);
            _ = expected.Append(Page);

            Write(writer, expected, "</body>");
            writer.Complete();

            Assert.Equal(expected.Length, writer.Length);
        }

        await pipe.Writer.CompleteAsync();

        ReadResult read = await pipe.Reader.ReadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected.ToString(), Encoding.UTF8.GetString(read.Buffer.ToArray()));
    }

    [Fact]
    public void MarkupAlreadyUtf8IsWrittenAsTextToAnyOtherWriter()
    {
        // Longer than one decoded chunk, with a pair of surrogates and two-byte letters across its edges.
        var page = new string('ж', 5000) + "😀" + new string('a', 4095) + "😀";

        using StringWriter writer = new();

        new Utf8HtmlContent(Encoding.UTF8.GetBytes(page)).WriteTo(writer);

        Assert.Equal(page, writer.ToString());
    }

    private static void Write(WebPipeTextWriter writer, StringBuilder expected, string value)
    {
        writer.Write(value);
        _ = expected.Append(value);
    }

    private static void Write(WebPipeTextWriter writer, StringBuilder expected, char value)
    {
        writer.Write(value);
        _ = expected.Append(value);
    }
}

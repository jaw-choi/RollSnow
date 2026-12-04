using NUnit.Framework;

public class AnalyticsClientTests
{
    [Test]
    public void Quote_EscapesJsonSpecialCharacters()
    {
        Assert.AreEqual("\"a\\\"b\\\\c\\nd\"", AnalyticsClient.Quote("a\"b\\c\nd"));
        Assert.AreEqual("\"\\u0001\"", AnalyticsClient.Quote("\u0001"));
        Assert.AreEqual("\"\"", AnalyticsClient.Quote(null));
        Assert.AreEqual("\"눈덩이\"", AnalyticsClient.Quote("눈덩이"));
    }

    [Test]
    public void Track_IsNoOp_WhenNotConfigured()
    {
        Assert.IsNull(AnalyticsClient.Instance);
        Assert.DoesNotThrow(() => AnalyticsClient.Track("run_end", "score", 1));
    }
}

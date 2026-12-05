using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

public class RankRewardResponseTests
{
    static IDictionary<string, object> Decode(object data) =>
        (IDictionary<string, object>)typeof(BackendRankReward)
            .GetMethod("GetRootData", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { data });

    [Test]
    public void FirebaseUnityObjectKeys_PreserveStatusAndNestedWinnerReceipt()
    {
        var receipt = new Dictionary<object, object> { { "weekKey", "20261130" }, { "rewardGold", 500L }, { "claimed", true } };
        var sdkData = new Dictionary<object, object> { { "success", true }, { "winners", new List<object> { receipt } } };
        var root = Decode(sdkData);
        Assert.AreEqual(true, root["success"]);
        var winners = (List<object>)root["winners"];
        var winner = Decode(winners[0]);
        Assert.AreEqual("20261130", winner["weekKey"]);
        Assert.AreEqual(500L, winner["rewardGold"]);
        Assert.AreEqual(true, winner["claimed"]);
    }

    [Test]
    public void WrappedStringKeys_AndEmptyResponse_AreHandled()
    {
        var root = Decode(new Dictionary<string, object> { { "data", new Dictionary<object, object> { { "success", true } } } });
        Assert.AreEqual(true, root["success"]);
        Assert.IsEmpty(Decode(null));
    }
}

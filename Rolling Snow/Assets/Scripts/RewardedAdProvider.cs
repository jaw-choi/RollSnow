using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;

public interface IRewardedAdHandle : IDisposable
{
    event Action Closed;
    event Action Failed;
    bool CanShow { get; }
    void Show(Action reward);
}
public interface IRewardedAdProvider
{
    void Initialize(Action ready);
    void Load(string unitId, Action<IRewardedAdHandle> completed);
}
public sealed class AdMobRewardedProvider : IRewardedAdProvider
{
    // 개인정보 동의 확인(필요한 지역만 창 표시)이 끝난 뒤에 광고 SDK를 시작한다.
    public void Initialize(Action ready) =>
        AdConsent.Gather(() => MobileAds.Initialize(_ => MobileAdsEventExecutor.ExecuteInUpdate(ready)));
    public void Load(string unitId, Action<IRewardedAdHandle> completed) =>
        RewardedAd.Load(unitId, new AdRequest(), (ad, error) => MobileAdsEventExecutor.ExecuteInUpdate(() =>
        {
            if (error != null || ad == null) { ad?.Destroy(); completed(null); }
            else completed(new Handle(ad));
        }));
    sealed class Handle : IRewardedAdHandle
    {
        RewardedAd ad;
        public event Action Closed;
        public event Action Failed;
        public Handle(RewardedAd value)
        {
            ad = value;
            ad.OnAdFullScreenContentClosed += () => MobileAdsEventExecutor.ExecuteInUpdate(() => Closed?.Invoke());
            ad.OnAdFullScreenContentFailed += _ => MobileAdsEventExecutor.ExecuteInUpdate(() => Failed?.Invoke());
        }
        public bool CanShow => ad != null && ad.CanShowAd();
        public void Show(Action reward) => ad.Show(_ => MobileAdsEventExecutor.ExecuteInUpdate(reward));
        public void Dispose() { ad?.Destroy(); ad = null; }
    }
}

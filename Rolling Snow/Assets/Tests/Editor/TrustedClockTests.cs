using System;
using NUnit.Framework;
using UnityEngine;

// 출석 시간 조작 방지(TrustedClock)의 EditMode 테스트.
// 실제 PlayerPrefs 키를 쓰므로 테스트 전 값을 백업하고 끝나면 되돌린다.
public class TrustedClockTests
{
    const string LastSeenKey = "TrustedClock.LastSeenUtcTicks";
    static readonly DateTime Real = new DateTime(2026, 12, 5, 3, 0, 0, DateTimeKind.Utc);

    string savedLastSeen, savedAttendance;
    DateTime device;
    double realtime;
    Func<DateTime> oldDevice;
    Func<double> oldRealtime;

    [SetUp]
    public void SetUp()
    {
        savedLastSeen = PlayerPrefs.GetString(LastSeenKey, null);
        savedAttendance = PlayerPrefs.GetString(AttendanceService.AttendanceKey, null);
        PlayerPrefs.DeleteKey(AttendanceService.AttendanceKey);
        oldDevice = TrustedClock.DeviceUtcNow;
        oldRealtime = TrustedClock.Realtime;
        device = Real;
        realtime = 100;
        TrustedClock.DeviceUtcNow = () => device;
        TrustedClock.Realtime = () => realtime;
        TrustedClock.ResetForTests();
    }

    [TearDown]
    public void TearDown()
    {
        TrustedClock.DeviceUtcNow = oldDevice;
        TrustedClock.Realtime = oldRealtime;
        TrustedClock.ResetForTests();
        Restore(LastSeenKey, savedLastSeen);
        Restore(AttendanceService.AttendanceKey, savedAttendance);
        PlayerPrefs.Save();
    }

    [Test]
    public void NetworkTime_IgnoresDeviceClockChanges()
    {
        TrustedClock.ApplyServerTime(Real);
        device = Real.AddDays(30); // 폰 날짜를 30일 앞으로
        realtime += 60;
        Assert.AreEqual(Real.AddSeconds(60), TrustedClock.UtcNow);
        Assert.IsFalse(TrustedClock.ClockRolledBack);
    }

    [Test]
    public void Offline_RollingClockBack_BlocksAttendance()
    {
        device = Real.AddDays(3); // 앞으로 돌려 보상을 받은 뒤
        _ = TrustedClock.UtcNow;
        device = Real; // 다시 원래대로 돌림
        Assert.IsTrue(TrustedClock.ClockRolledBack);
        Assert.IsFalse(new AttendanceService().IsClaimableToday());
    }

    [Test]
    public void Offline_NormalClock_AllowsAttendance()
    {
        _ = TrustedClock.UtcNow;
        device = Real.AddMinutes(5); // 작은 오차·시간 흐름은 허용
        Assert.IsFalse(TrustedClock.ClockRolledBack);
        Assert.IsTrue(new AttendanceService().IsClaimableToday());
    }

    [Test]
    public void NetworkTime_ClearsEarlierForwardJump()
    {
        device = Real.AddDays(3);
        _ = TrustedClock.UtcNow;
        TrustedClock.ApplyServerTime(Real); // 인터넷 시간이 기준
        TrustedClock.ResetForTests(keepLastSeen: true); // 다음 실행이 오프라인이어도
        device = Real;
        Assert.IsFalse(TrustedClock.ClockRolledBack);
    }

    static void Restore(string key, string value)
    {
        if (value == null) PlayerPrefs.DeleteKey(key);
        else PlayerPrefs.SetString(key, value);
    }
}

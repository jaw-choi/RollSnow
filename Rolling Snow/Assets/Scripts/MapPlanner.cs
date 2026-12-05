using System;
using System.Collections.Generic;

// 맵 구간 순서를 정한다(Unity와 무관한 순수 로직, 테스트 가능).
// - 시드가 같으면 누구나 같은 순서 → 날짜 시드면 그날은 모두 같은 맵.
// - 한 바퀴(라운드)마다 모든 구간을 한 번씩 쓰고 다음 바퀴는 다시 섞는다(같은 순서 반복 없음).
// - 첫 바퀴는 쉬운 구간 → 어려운 구간 순(같은 등급 안에서는 섞음).
// - 이후 바퀴는 어려운 구간이 연달아 나오지 않게 하고(쉬운 구간 사이에 끼움), 같은 구간이 바로 이어지지 않게 한다.
public class MapPlanner
{
    readonly int[] tier; // 0 쉬움, 1 보통, 2 어려움
    readonly Random rng;
    readonly List<int> queue = new List<int>();
    int round;
    int last = -1;

    public int Count => tier.Length;
    public int Round => round;

    // difficulty: 구간별 난이도 점수(예: 장애물 수). 순위를 셋으로 나눠 등급을 매긴다.
    public MapPlanner(IList<int> difficulty, int seed)
    {
        int n = difficulty.Count;
        tier = new int[n];
        var byDifficulty = new List<int>();
        for (int i = 0; i < n; i++) byDifficulty.Add(i);
        byDifficulty.Sort((a, b) => difficulty[a] != difficulty[b] ? difficulty[a].CompareTo(difficulty[b]) : a.CompareTo(b));
        for (int rank = 0; rank < n; rank++)
            tier[byDifficulty[rank]] = rank * 3 / Math.Max(1, n);
        rng = new Random(seed);
    }

    // 한국 날짜 → 시드 (예: 2026-12-05 → 20261205)
    public static int DailySeed(DateTime kst) => kst.Year * 10000 + kst.Month * 100 + kst.Day;

    public int Tier(int index) => tier[index];

    // 다음 구간. isAvailable이 false인 구간(이미 화면에 깔린 것)은 건너뛰고 뒤에서 쓴다. 쓸 수 있는 게 없으면 -1.
    public int Next(Func<int, bool> isAvailable = null)
    {
        if (tier.Length == 0) return -1;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (queue.Count == 0 || attempt == 1) FillRound();
            for (int i = 0; i < queue.Count; i++)
            {
                int index = queue[i];
                if (isAvailable != null && !isAvailable(index)) continue;
                queue.RemoveAt(i);
                last = index;
                return index;
            }
        }
        return -1;
    }

    void FillRound()
    {
        List<int> order;
        if (round == 0)
        {
            // 섞은 뒤 등급으로 안정 정렬: 쉬움 → 보통 → 어려움, 같은 등급 안은 섞인 순서
            var shuffled = Shuffled(i => true);
            order = new List<int>();
            for (int t = 0; t <= 2; t++)
                foreach (int index in shuffled)
                    if (tier[index] == t) order.Add(index);
        }
        else
        {
            order = Interleave();
        }

        queue.AddRange(order);
        round++;
    }

    // 쉬움·보통 구간을 섞어 늘어놓고, 어려운 구간은 그 사이 빈칸에 하나씩 넣는다 → 어려운 구간이 붙지 않는다.
    // 직전 구간이 어려우면 맨 앞 빈칸은 쓰지 않는다(그래서 맨 앞은 쉬운 구간). 쉬운 구간 맨 앞이 직전 구간이면 바꾼다.
    List<int> Interleave()
    {
        var easy = Shuffled(i => tier[i] != 2);
        var hard = Shuffled(i => tier[i] == 2);
        bool lastHard = last >= 0 && tier[last] == 2;
        if (!lastHard && easy.Count > 1 && easy[0] == last) (easy[0], easy[1]) = (easy[1], easy[0]);

        var gaps = new List<int>();
        for (int g = lastHard ? 1 : 0; g <= easy.Count; g++) gaps.Add(g);
        for (int i = gaps.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (gaps[i], gaps[j]) = (gaps[j], gaps[i]);
        }

        var hardAtGap = new Dictionary<int, int>();
        var extra = new List<int>(); // 빈칸보다 어려운 구간이 많으면(쉬운 구간이 너무 적음) 끝에 붙인다
        for (int h = 0; h < hard.Count; h++)
        {
            if (h < gaps.Count) hardAtGap[gaps[h]] = hard[h];
            else extra.Add(hard[h]);
        }
        var order = new List<int>();
        for (int g = 0; g <= easy.Count; g++)
        {
            if (hardAtGap.TryGetValue(g, out int h)) order.Add(h);
            if (g < easy.Count) order.Add(easy[g]);
        }
        order.AddRange(extra);
        return order;
    }

    List<int> Shuffled(Func<int, bool> include)
    {
        var list = new List<int>();
        for (int i = 0; i < tier.Length; i++)
            if (include(i)) list.Add(i);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }
}

using System;
using System.Collections.Generic;

namespace FactoryEscape.Escape
{
    // 단계 결과 보고서의 칭호. 표시 문구는 결과 화면이 Frontend 번역 키(RoundTitle.NameKey·RuleKey)로 띄운다.
    public enum RoundTitleKind
    {
        EmployeeOfTheMonth, // 이달의 우수사원: 미션 완료 1위
        SalaryThief, // 월급 루팡: 미션 0개 중 생존 시간 1위
        WalkingSandbag, // 걸어 다니는 샌드백: 피격 1위
        MonstersFavorite, // 최애의 아이: 괴물 흉내 + 추격 합산 1위
        DiedInMeeting, // 회의 중 사망: 통화 중에 죽음(1위가 아니라 해당자 전원)
        Marathoner, // 마라토너: 이동 거리 1위
        LastSurvivor, // 최후의 생존자: 생존 시간 1위
    }

    public readonly struct RoundTitle
    {
        public RoundTitle(RoundTitleKind kind, IReadOnlyList<int> winners, int value)
        {
            Kind = kind;
            Winners = winners;
            Value = value;
        }

        public RoundTitleKind Kind { get; }

        // RoundPlayerResult 배열의 인덱스. 동점이면 여럿이다.
        public IReadOnlyList<int> Winners { get; }

        // 1위 값(미션 수, 피격 수, 흉내+추격 횟수, m, 초). 회의 중 사망은 해당자 수.
        public int Value { get; }

        public string NameKey => "roundTitle" + Kind;
        public string RuleKey => "roundTitle" + Kind + "Rule";
    }

    // 결과 목록만으로 계산하므로 모든 피어가 같은 칭호를 얻는다. 값이 0이면 주지 않고, 동점이면 모두 준다.
    public static class RoundTitles
    {
        public static List<RoundTitle> Compute(IReadOnlyList<RoundPlayerResult> results)
        {
            var titles = new List<RoundTitle>();
            AddTop(titles, results, RoundTitleKind.EmployeeOfTheMonth, r => r.MissionsDone);
            AddTop(
                titles,
                results,
                RoundTitleKind.SalaryThief,
                r => r.MissionsDone == 0 ? r.SurvivalSeconds : 0
            );
            AddTop(titles, results, RoundTitleKind.WalkingSandbag, r => r.Hits);
            AddTop(titles, results, RoundTitleKind.MonstersFavorite, r => r.Mimicked + r.Chased);

            var died = new List<int>();
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].DiedInCall)
                {
                    died.Add(i);
                }
            }

            if (died.Count > 0)
            {
                titles.Add(new RoundTitle(RoundTitleKind.DiedInMeeting, died, died.Count));
            }

            AddTop(titles, results, RoundTitleKind.Marathoner, r => r.Distance);
            AddTop(titles, results, RoundTitleKind.LastSurvivor, r => r.SurvivalSeconds);
            return titles;
        }

        private static void AddTop(
            List<RoundTitle> titles,
            IReadOnlyList<RoundPlayerResult> results,
            RoundTitleKind kind,
            Func<RoundPlayerResult, int> score
        )
        {
            int best = 0;
            var winners = new List<int>();
            for (int i = 0; i < results.Count; i++)
            {
                int value = score(results[i]);
                if (value <= 0 || value < best)
                {
                    continue;
                }

                if (value > best)
                {
                    best = value;
                    winners.Clear();
                }

                winners.Add(i);
            }

            if (winners.Count > 0)
            {
                titles.Add(new RoundTitle(kind, winners, best));
            }
        }
    }
}

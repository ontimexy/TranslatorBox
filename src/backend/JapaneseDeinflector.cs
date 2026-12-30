using System;
using System.Collections.Generic;

namespace GameTranslator
{
    public class DeinflectCandidate
    {
        public string Term { get; set; }
        public string Reason { get; set; }
        public int Depth { get; set; }
    }

    /// <summary>
    /// Recursive Yomitan-style Japanese deinflector supporting multi-step verb & adjective conjugations
    /// (masu, te/ta/teiru, nai, tai, potential, passive, causative, conditional, i-adjective, irregulars).
    /// </summary>
    public static class JapaneseDeinflector
    {
        private class Rule
        {
            public string KanaIn;
            public string KanaOut;
            public string Reason;

            public Rule(string kIn, string kOut, string reason)
            {
                KanaIn = kIn;
                KanaOut = kOut;
                Reason = reason;
            }
        }

        private static readonly Rule[] Rules = new Rule[]
        {
            // Compound polite / progressive / auxiliary tails (longest first)
            new Rule("ていませんでした", "て", "过去否定进行"),
            new Rule("でいませんでした", "で", "过去否定进行"),
            new Rule("ていました", "て", "过去进行礼貌"),
            new Rule("でいました", "で", "过去进行礼貌"),
            new Rule("ていません", "て", "否定进行礼貌"),
            new Rule("でいません", "で", "否定进行礼貌"),
            new Rule("ていました", "る", "过去进行礼貌"),
            new Rule("ています", "て", "进行礼貌"),
            new Rule("でいます", "で", "进行礼貌"),
            new Rule("ていなかった", "て", "过去否定进行"),
            new Rule("でいなかった", "で", "过去否定进行"),
            new Rule("ていない", "て", "否定进行"),
            new Rule("でいない", "で", "否定进行"),
            new Rule("ていた", "て", "过去进行"),
            new Rule("でいた", "で", "过去进行"),
            new Rule("ている", "て", "正在进行"),
            new Rule("でいる", "で", "正在进行"),
            new Rule("てる", "て", "口语进行"),
            new Rule("でる", "で", "口语进行"),
            new Rule("てた", "て", "口语过去进行"),
            new Rule("でた", "で", "口语过去进行"),
            new Rule("てしまった", "て", "完了/遗憾"),
            new Rule("でしまった", "で", "完了/遗憾"),
            new Rule("てしまう", "て", "完了"),
            new Rule("でしまう", "で", "完了"),
            new Rule("ちゃった", "て", "口语完了"),
            new Rule("じゃった", "で", "口语完了"),
            new Rule("ちゃう", "て", "口语完了"),
            new Rule("じゃう", "で", "口语完了"),
            new Rule("てみる", "て", "尝试"),
            new Rule("てみた", "て", "尝试"),
            new Rule("ておく", "て", "预先"),
            new Rule("ておいた", "て", "预先"),
            new Rule("てくる", "て", "趋势"),
            new Rule("てきた", "て", "趋势"),
            new Rule("ていく", "て", "持续"),
            new Rule("ていった", "て", "持续"),
            new Rule("てくれる", "て", "授受"),
            new Rule("てくれた", "て", "授受"),
            new Rule("てあげる", "て", "授受"),
            new Rule("てもらう", "て", "授受"),
            new Rule("てください", "て", "请求"),
            new Rule("でください", "で", "请求"),

            // Negative past / polite negative past
            new Rule("ませんでした", "ます", "过去否定礼貌"),
            new Rule("くなかった", "い", "形容词过去否定"),
            new Rule("くありません", "い", "形容词否定礼貌"),
            new Rule("なかった", "ない", "过去否定"),
            new Rule("なくて", "ない", "否定连接"),
            new Rule("なければ", "ない", "否定条件"),
            new Rule("なきゃ", "ない", "必须"),

            // Polite masu stems
            new Rule("ました", "ます", "过去礼貌"),
            new Rule("ません", "ます", "否定礼貌"),
            new Rule("ましょう", "ます", "劝诱礼貌"),

            // Masu -> dictionary forms (Ichidan + Godan + Irregular)
            new Rule("します", "する", "礼貌形"),
            new Rule("来ます", "来る", "礼貌形"),
            new Rule("きます", "くる", "礼貌形"),
            new Rule("きます", "く", "礼貌形"),
            new Rule("ぎます", "ぐ", "礼貌形"),
            new Rule("します", "す", "礼貌形"),
            new Rule("ちます", "つ", "礼貌形"),
            new Rule("にます", "ぬ", "礼貌形"),
            new Rule("びます", "ぶ", "礼貌形"),
            new Rule("みます", "む", "礼貌形"),
            new Rule("ります", "る", "礼貌形"),
            new Rule("います", "う", "礼貌形"),
            new Rule("ます", "る", "礼貌形"),

            // Irregular verbs
            new Rule("しなかった", "する", "过去否定"),
            new Rule("しない", "する", "否定形"),
            new Rule("した", "する", "过去形"),
            new Rule("して", "する", "て形"),
            new Rule("された", "する", "被动过去"),
            new Rule("される", "する", "被动形"),
            new Rule("させた", "する", "使役过去"),
            new Rule("させる", "する", "使役形"),
            new Rule("できる", "する", "可能形"),
            new Rule("できた", "する", "可能过去"),
            new Rule("できない", "する", "可能否定"),
            new Rule("来ない", "来る", "否定形"),
            new Rule("来た", "来る", "过去形"),
            new Rule("来て", "来る", "て形"),
            new Rule("行った", "行く", "过去形"),
            new Rule("行って", "行く", "て形"),
            new Rule("よかった", "いい", "过去形"),
            new Rule("よくない", "いい", "否定形"),

            // Causative-passive / Causative / Passive / Potential
            new Rule("させられる", "る", "使役被动"),
            new Rule("させられた", "る", "使役被动"),
            new Rule("させられない", "る", "使役被动否定"),
            new Rule("させる", "る", "使役形"),
            new Rule("させた", "る", "使役过去"),
            new Rule("させない", "る", "使役否定"),
            new Rule("られる", "る", "被动/可能"),
            new Rule("られた", "る", "被动/可能"),
            new Rule("られない", "る", "可能否定"),
            new Rule("かれる", "く", "被动形"),
            new Rule("がれる", "ぐ", "被动形"),
            new Rule("される", "す", "被动形"),
            new Rule("たれる", "つ", "被动形"),
            new Rule("なれる", "ぬ", "被动形"),
            new Rule("ばれる", "ぶ", "被动形"),
            new Rule("まれる", "む", "被动形"),
            new Rule("られる", "る", "被动形"),
            new Rule("われる", "う", "被动形"),
            new Rule("ける", "く", "可能形"),
            new Rule("げる", "ぐ", "可能形"),
            new Rule("せる", "す", "可能形"),
            new Rule("てる", "つ", "可能形"),
            new Rule("ねる", "ぬ", "可能形"),
            new Rule("べる", "ぶ", "可能形"),
            new Rule("める", "む", "可能形"),
            new Rule("れる", "る", "可能形"),
            new Rule("える", "う", "可能形"),

            // Desiderative (-tai)
            new Rule("たかった", "たい", "过去愿望"),
            new Rule("たくない", "たい", "否定愿望"),
            new Rule("きたい", "く", "愿望形"),
            new Rule("ぎたい", "ぐ", "愿望形"),
            new Rule("したい", "す", "愿望形"),
            new Rule("ちたい", "つ", "愿望形"),
            new Rule("にたい", "ぬ", "愿望形"),
            new Rule("びたい", "ぶ", "愿望形"),
            new Rule("みたい", "む", "愿望形"),
            new Rule("りたい", "る", "愿望形"),
            new Rule("いたい", "う", "愿望形"),
            new Rule("たい", "る", "愿望形"),

            // Negative (-nai / -nu / -n)
            new Rule("かない", "く", "否定形"),
            new Rule("がない", "ぐ", "否定形"),
            new Rule("さない", "す", "否定形"),
            new Rule("たない", "つ", "否定形"),
            new Rule("なない", "ぬ", "否定形"),
            new Rule("ばない", "ぶ", "否定形"),
            new Rule("まない", "む", "否定形"),
            new Rule("らない", "る", "否定形"),
            new Rule("わない", "う", "否定形"),
            new Rule("ない", "る", "否定形"),
            new Rule("ず", "る", "书面否定"),
            new Rule("ぬ", "る", "书面否定"),

            // Past (-ta / -da) & Te-form (-te / -de) + Tara/Tari
            new Rule("たら", "た", "条件形"),
            new Rule("だら", "だ", "条件形"),
            new Rule("たり", "た", "列举形"),
            new Rule("だり", "だ", "列举形"),
            new Rule("いた", "く", "过去形"),
            new Rule("いだ", "ぐ", "过去形"),
            new Rule("した", "す", "过去形"),
            new Rule("った", "う", "过去形"),
            new Rule("った", "つ", "过去形"),
            new Rule("った", "る", "过去形"),
            new Rule("んだ", "ぬ", "过去形"),
            new Rule("んだ", "ぶ", "过去形"),
            new Rule("んだ", "む", "过去形"),
            new Rule("た", "る", "过去形"),

            new Rule("いて", "く", "て形"),
            new Rule("いで", "ぐ", "て形"),
            new Rule("して", "す", "て形"),
            new Rule("って", "う", "て形"),
            new Rule("って", "つ", "て形"),
            new Rule("って", "る", "て形"),
            new Rule("んで", "ぬ", "て形"),
            new Rule("んで", "ぶ", "て形"),
            new Rule("んで", "む", "て形"),
            new Rule("て", "る", "て形"),

            // Conditional (-ba) & Volitional (-you / -ou)
            new Rule("ければ", "い", "形容词假定"),
            new Rule("けば", "く", "假定形"),
            new Rule("げば", "ぐ", "假定形"),
            new Rule("せば", "す", "假定形"),
            new Rule("てば", "つ", "假定形"),
            new Rule("ねば", "ぬ", "假定形"),
            new Rule("べば", "ぶ", "假定形"),
            new Rule("めば", "む", "假定形"),
            new Rule("れば", "る", "假定形"),
            new Rule("えば", "う", "假定形"),
            new Rule("こう", "く", "意志形"),
            new Rule("ごう", "ぐ", "意志形"),
            new Rule("そう", "す", "意志形"),
            new Rule("とう", "つ", "意志形"),
            new Rule("のう", "ぬ", "意志形"),
            new Rule("ぼう", "ぶ", "意志形"),
            new Rule("もう", "む", "意志形"),
            new Rule("ろう", "る", "意志形"),
            new Rule("おう", "う", "意志形"),
            new Rule("よう", "る", "意志形"),

            // i-Adjectives
            new Rule("かった", "い", "形容词过去"),
            new Rule("くない", "い", "形容词否定"),
            new Rule("くて", "い", "形容词连接"),
            new Rule("すぎる", "い", "过于…"),
            new Rule("すぎた", "い", "过于…"),
            new Rule("く", "い", "副词形"),
            new Rule("さ", "い", "名词化"),

            // Trailing copula / particles attached by OCR
            new Rule("だった", "", "过去断定"),
            new Rule("でした", "", "礼貌过去"),
            new Rule("です", "", "礼貌体"),
            new Rule("だ", "", "简体断定"),
            new Rule("な", "", "な形容词连体")
        };

        public static List<DeinflectCandidate> Deinflect(string word)
        {
            List<DeinflectCandidate> results = new List<DeinflectCandidate>();
            if (string.IsNullOrWhiteSpace(word) || word.Length < 2) return results;

            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            Queue<DeinflectCandidate> queue = new Queue<DeinflectCandidate>();

            DeinflectCandidate root = new DeinflectCandidate();
            root.Term = word.Trim();
            root.Reason = "";
            root.Depth = 0;

            visited.Add(root.Term);
            queue.Enqueue(root);

            while (queue.Count > 0 && results.Count < 48)
            {
                DeinflectCandidate cur = queue.Dequeue();
                if (cur.Depth >= 4) continue;

                for (int i = 0; i < Rules.Length; i++)
                {
                    Rule r = Rules[i];
                    if (cur.Term.Length <= r.KanaIn.Length) continue;
                    if (!cur.Term.EndsWith(r.KanaIn, StringComparison.Ordinal)) continue;

                    string nextTerm = cur.Term.Substring(0, cur.Term.Length - r.KanaIn.Length) + r.KanaOut;
                    if (nextTerm.Length < 2) continue;
                    if (visited.Contains(nextTerm)) continue;

                    visited.Add(nextTerm);
                    DeinflectCandidate next = new DeinflectCandidate();
                    next.Term = nextTerm;
                    next.Reason = string.IsNullOrEmpty(cur.Reason) ? r.Reason : (r.Reason + "·" + cur.Reason);
                    next.Depth = cur.Depth + 1;

                    results.Add(next);
                    queue.Enqueue(next);
                }
            }

            return results;
        }
    }
}

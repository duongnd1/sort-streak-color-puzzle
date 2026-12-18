using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using static SortStreak.GameScreen;

namespace SortStreak
{
    public static class CampaignGuideAudit
    {
        const string FileName = "Assets/Resources/Levels/UnifiedCampaign.json";
        const string Report = "Builds/Campaign/";
        // Guide entries are flat objects. Reject unfamiliar formatting before writing.
        static readonly Regex Arrays = new Regex(@"(""guide""\s*:\s*)\[[^\[\]]*\]");
        const string Menu = "Tools/Sort Streak/Campaign/";

        [MenuItem(Menu + "Validate All Guides")]
        public static void Validate() { Run(false, false, false); }
        [MenuItem(Menu + "Preview Guide Repairs")]
        public static void Preview() { Run(true, true, false); }
        [MenuItem(Menu + "Repair Invalid Guides")]
        public static void Repair() { Run(true, false, true); }
        [MenuItem(Menu + "Generate Missing Guides")]
        public static void Generate() { Run(false, true, true); }
        [MenuItem(Menu + "Repair and Validate All")]
        public static void RepairAll() { Run(true, true, true); Validate(); }

        static MainExpansionBank Read(string raw)
        {
            var bank = JsonUtility.FromJson<MainExpansionBank>(raw);
            if (!CampaignCatalog.Valid(bank) || bank.levels.Length != 200)
                throw new InvalidDataException("Campaign schema, ID or chapter mismatch");
            return bank;
        }

        static void Run(bool invalid, bool missing, bool apply)
        {
            Directory.CreateDirectory(Report);
            string raw = File.ReadAllText(FileName);
            var bank = Read(raw);
            var steps = new Dictionary<string, Board.SegmentMove>();
            var csv = new StringBuilder("id,target,before,stepsBefore,after,stepsAfter,boardHash\n");
            int i = 0, changed = 0, failures = 0;
            string output = Arrays.Replace(raw, match =>
            {
                var l = bank.levels[i++];
                string before = CampaignCatalog.Replay(l, steps);
                string result = match.Value;
                int count = l.guide == null ? 0 : l.guide.Length;
                if (before != "PASS" && (before == "Missing" ? missing : invalid))
                {
                    if (l.target == "Tutorial") throw new InvalidDataException("Manual tutorial review required");
                    var board = VerifiedBoard.FromSnapshot(l.board);
                    List<Board.SegmentMove> path;
                    var status = board.Solve(12000, out path);
                    if (status != VerifiedSearchStatus.Solved)
                        throw new InvalidDataException("Level " + l.id + " " + status);
                    l.guide = path.ConvertAll(m => new PilotGuideStep {
                        source = m.Source, cut = m.StartIndex, destination = m.Destination }).ToArray();
                    result = match.Groups[1].Value + "[" +
                        string.Join(",", Array.ConvertAll(l.guide, g => JsonUtility.ToJson(g))) + "]";
                    changed++;
                }
                string after = CampaignCatalog.Replay(l, steps);
                if (after != "PASS") failures++;
                csv.AppendLine(string.Join(",", l.id, l.target, before, count, after,
                    l.guide == null ? 0 : l.guide.Length, Hash128.Compute(JsonUtility.ToJson(l.board))));
                return result;
            });
            if (i != bank.levels.Length || Arrays.Replace(raw, "") != Arrays.Replace(output, ""))
                throw new InvalidDataException("Unexpected guide layout");
            string name = apply ? "repairs" : invalid || missing ? "preview" : "validation";
            File.WriteAllText(Report + name + ".csv", csv.ToString());
            Debug.Log("[Campaign] " + name + " changed=" + changed + " failures=" + failures);
            if (failures != 0 && (invalid == missing)) throw new InvalidDataException("See " + name + ".csv");
            if (changed == 0) return;
            var check = Read(output);
            for (int k = 0; k < i; ++k)
            {
                var l = check.levels[k];
                if (JsonUtility.ToJson(l) != JsonUtility.ToJson(bank.levels[k]))
                    throw new InvalidDataException("Round trip mismatch at " + l.id);
                string state = CampaignCatalog.Replay(l, steps);
                if (state != "PASS")
                {
                    if (state == "Missing" ? missing : invalid) throw new InvalidDataException(state);
                    continue;
                }
                var b = VerifiedBoard.FromSnapshot(l.board);
                foreach (var g in l.guide)
                    if (b.ExecuteTracked(g.Move, out _) != VerifiedMoveStatus.Applied)
                        throw new InvalidDataException("Tracked move failed at " + l.id);
                if (!b.Won) throw new InvalidDataException("Tracked win failed at " + l.id);
            }
            File.WriteAllText(Report + "candidate.json", output, new UTF8Encoding(false));
            if (!apply) return;
            if (File.ReadAllText(FileName) != raw) throw new IOException("Source changed during audit");
            string tmp = FileName + ".tmp";
            File.WriteAllText(tmp, output, new UTF8Encoding(false));
            File.Replace(tmp, FileName, null);
            AssetDatabase.ImportAsset(FileName, ImportAssetOptions.ForceSynchronousImport);
        }
    }
}

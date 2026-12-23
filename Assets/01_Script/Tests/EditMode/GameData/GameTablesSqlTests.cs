using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DeepColony.Core;
using NUnit.Framework;

// 코드에서 수치를 넣거나 빼고 서버 표를 고치지 않으면 로그인이 막히거나 값이 0이 된다
public class GameTablesSqlTests
{
    static readonly string[] CodeOnly = { "tick", "mapSeed", "maxMonsters", "hqRadius", "regionsPerSide", "cellsPerRegion", "cellSize", "startRegion" };

    static string Sql() => string.Join("\n", Directory.GetFiles("supabase/migrations", "*.sql").OrderBy(p => p, StringComparer.Ordinal).Select(File.ReadAllText));

    static string[] Names(string text, string pattern) => Regex.Matches(text, pattern, RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToArray();

    [Test]
    public void Settings_MatchGameConfig()
    {
        string sql = Sql();
        var removed = Names(sql, @"delete from public\.game_settings where key in \(([^)]*)\)").SelectMany(s => Names(s, @"'(\w+)'"));
        var inTable = Names(sql, @"^  \('(\w+)', [\d.]+, '").Except(removed);
        var inCode = typeof(GameConfig).GetFields().Where(f => f.FieldType == typeof(float) || f.FieldType == typeof(int) || f.FieldType == typeof(uint)).Select(f => f.Name);
        CollectionAssert.AreEquivalent(inCode.Except(CodeOnly), inTable);
    }

    [TestCase("hq_stats", typeof(HqStats))]
    [TestCase("building_stats", typeof(BuildingRow))]
    [TestCase("miner_stats", typeof(MinerRow))]
    [TestCase("mech_stats", typeof(MechRow))]
    [TestCase("monster_stats", typeof(MonsterRow))]
    [TestCase("research_stats", typeof(ResearchRow))]
    [TestCase("tier_stats", typeof(TierRow))]
    public void Columns_MatchRow(string table, Type row)
    {
        string sql = Sql();
        string body = Regex.Match(sql, $@"create table public\.{table} \(\r?\n(.*?)\r?\n\);", RegexOptions.Singleline).Groups[1].Value;
        var columns = Names(body, @"^  ""?(\w+)")
            .Concat(Names(sql, $@"alter table public\.{table} add column ""?(\w+)"))
            .Except(Names(sql, $@"alter table public\.{table} drop column ""?(\w+)")).Except(new[] { "id" });
        CollectionAssert.AreEquivalent(row.GetFields().Select(f => f.Name), columns);
    }
}

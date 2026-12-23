using System;
using System.Linq;
using DeepColony.Core;
using NUnit.Framework;
using UnityEngine;

public class GameTablesTests
{
    static T[] Rows<T, TType>(Func<int, object> stats, Action<T, string> name) where TType : Enum =>
        Enum.GetNames(typeof(TType)).Select((n, i) => Row(stats(i), (T r) => name(r, n))).ToArray();

    static T Row<T>(object stats, Action<T> name)
    {
        var row = JsonUtility.FromJson<T>(JsonUtility.ToJson(stats));
        name(row);
        return row;
    }

    static GameTables Valid()
    {
        var c = new GameConfig();
        return new GameTables
        {
            hq = new[] { c.hq },
            buildings = Rows<BuildingRow, BuildingType>(i => c.buildings[i], (r, n) => r.type = n),
            mechs = Rows<MechRow, MechType>(i => c.mechs[i], (r, n) => r.type = n),
            miners = new[] { Row<MinerRow>(c.miner, r => r.type = "Miner"), Row<MinerRow>(c.crystalMiner, r => r.type = "CrystalMiner") },
            monsters = Rows<MonsterRow, MonsterType>(i => new MonsterRow { hpMul = i + 1 }, (r, n) => r.type = n),
            research = Rows<ResearchRow, Research>(i => new ResearchRow { step = i + 1 }, (r, n) => r.type = n),
            tiers = Enumerable.Range(0, 3).Select(i => new TierRow { tier = i, oreRate = i + 1 }).ToArray(),
            settings = new[] { new SettingRow { key = "startOre", value = 90.5 }, new SettingRow { key = "waveCount", value = 7 } },
        };
    }

    [Test]
    public void Apply_PutsRowsInEnumOrder_WhateverTheTableOrder()
    {
        var tables = Valid();
        Array.Reverse(tables.buildings);
        Array.Reverse(tables.monsters);
        Array.Reverse(tables.tiers);
        var config = new GameConfig();
        Assert.IsNull(tables.Apply(config));
        Assert.AreEqual(new GameConfig().Of(BuildingType.Gun).dps, config.Of(BuildingType.Gun).dps);
        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f, 4f }, config.monsterHpMul);
        CollectionAssert.AreEqual(new[] { 1f, 2f, 3f }, config.tierRate);
        Assert.AreEqual(90.5f, config.startOre);
        Assert.AreEqual(7, config.waveCount);
    }

    [Test]
    public void Apply_RejectsMissingAndDuplicateRows()
    {
        var tables = Valid();
        tables.buildings = tables.buildings.Skip(1).ToArray();
        StringAssert.Contains("Gun", tables.Apply(new GameConfig()));
        tables = Valid();
        tables.mechs = tables.mechs.Append(tables.mechs[0]).ToArray();
        StringAssert.Contains("mech_stats", tables.Apply(new GameConfig()));
        Assert.IsNotNull(new GameTables().Apply(new GameConfig()));
    }

    [TestCase("startOer", 1)]
    [TestCase("cellSize", 1)]
    [TestCase("buildings", 1)]
    [TestCase("waveCount", 1.5)]
    public void Apply_RejectsBadSettings(string key, double value)
    {
        var tables = Valid();
        tables.settings = new[] { new SettingRow { key = key, value = value } };
        StringAssert.Contains(key, tables.Apply(new GameConfig()));
    }
}

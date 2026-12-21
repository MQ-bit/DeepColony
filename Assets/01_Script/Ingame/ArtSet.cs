using System;
using UnityEngine;

namespace DeepColony.Game
{
    // 비어 있는 칸은 기본 도형으로 그린다.
    [Serializable]
    public class ArtSet
    {
        public GameObject hq;
        public GameObject hqRoof;
        public GameObject pad;
        public GameObject gunBase;
        public GameObject gunBaseUp;
        public GameObject shaft;
        public GameObject generator;
        public GameObject generatorUp;
        public GameObject cooler;
        public GameObject radar;
        public GameObject repairBay;
        public GameObject repairRoof;
        public GameObject depot;
        public GameObject landingPad;
        public GameObject drill;
        public GameObject lander;
        public GameObject truck;
        public GameObject elevator;
        public GameObject terrainTall;
        public GameObject terrainLow;
        public GameObject terrainSlope;
        public GameObject rockTile;
        public GameObject veinTile;
        public GameObject[] decor = new GameObject[0];
        public GameObject[] rocksSmall = new GameObject[0];
        public GameObject[] rocksLarge = new GameObject[0];
        public GameObject[] rockSpires = new GameObject[0];
    }
}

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
        public GameObject gunBase;
        public GameObject gunBaseUp;
        [Tooltip("태양광 패널")]
        public GameObject generator;
        [Tooltip("강화한 태양광 패널")]
        public GameObject generatorUp;
        public GameObject battery;
        [Tooltip("전력 중계기. 가늘게 늘여 철탑으로 쓴다")]
        public GameObject relay;
        [Tooltip("MechType 순서: Kestrel, Bastion, Cinder")]
        public GameObject[] mechs = new GameObject[0];
        [Tooltip("MonsterType 순서: Nibbler, Spitter, Stomper, Flapper")]
        public GameObject[] monsters = new GameObject[0];
        public GameObject cooler;
        public GameObject radar;
        public GameObject repairBay;
        public GameObject repairRoof;
        public GameObject depot;
        public GameObject landingPad;
        public GameObject drill;
        public GameObject lander;
        public GameObject terrainTall;
        public GameObject terrainLow;
        public GameObject terrainSlope;
        public GameObject[] decor = new GameObject[0];
        public GameObject[] rocksSmall = new GameObject[0];
        public GameObject[] rocksLarge = new GameObject[0];
        public GameObject[] rockSpires = new GameObject[0];
        [Tooltip("높은 쪽이 -Z, 벽면이 +Z인 직선 절벽 조각 (길이 20, 높이 약 14.4)")]
        public GameObject[] cliffWalls = new GameObject[0];
        public Material cliffMaterial;
        public Material rockMaterial;
        [Tooltip("광맥·결정맥 바위. 회색 계열이어야 광석 색이 잘 입혀진다")]
        public Material depositMaterial;
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlmostDelivered.Frontend
{
    public sealed class MissionPlanet
    {
        public int Id { get; }
        public string SceneName { get; }
        public string Name { get; }
        public string ZoneName { get; }
        public string RightsStatus { get; }
        public string Briefing { get; }
        public string NavigatorCue { get; }
        public Color Color { get; }
        public int Seed { get; }

        public MissionPlanet(int id, string sceneName, string name, string zoneName,
            string rightsStatus, string briefing, string navigatorCue, Color color, int seed)
        {
            Id = id;
            SceneName = sceneName;
            Name = name;
            ZoneName = zoneName;
            RightsStatus = rightsStatus;
            Briefing = briefing;
            NavigatorCue = navigatorCue;
            Color = color;
            Seed = seed;
        }
    }

    /// <summary>One delivery contract per planet for the first playable prototype.</summary>
    public static class MissionPlanetCatalog
    {
        public const int CivicWorld = 1;
        public const int QuarryWorld = 2;
        public const int IcePortWorld = 3;

        private static readonly MissionPlanet[] Planets =
        {
            new MissionPlanet(CivicWorld, "MissionPrototype", "녹지형 노동도시", "온실 외곽",
                "양갱인간 시민권 인정", "회복 중인 온실 도시에서 분실 화물을 찾습니다.\n물류차단파가 회사의 운송로를 감시하고 있습니다.",
                "PlanetCivic", new Color(.30f, .73f, .43f), 4711),
            new MissionPlanet(QuarryWorld, "MissionRedQuarry", "붉은 채굴지", "폐광 운송로",
                "양갱인간을 회사 자산으로 분류", "폐광과 굴착 장비 사이에서 화물을 회수합니다.\n광산 해방단은 화물을 우선 파괴하려 합니다.",
                "PlanetQuarry", new Color(.83f, .38f, .22f), 6127),
            new MissionPlanet(IcePortWorld, "MissionIcePort", "빙설 물류항", "봉쇄 물류항",
                "권리 인정 · 비상조치로 시행 제한", "봉쇄된 설원 물류항을 통과해야 합니다.\n보안 장비를 탈취한 이탈대가 원거리 진형을 유지합니다.",
                "PlanetIcePort", new Color(.51f, .78f, .91f), 8831)
        };

        public static IReadOnlyList<MissionPlanet> All => Planets;
        public static bool IsValidId(int id) => id >= CivicWorld && id <= IcePortWorld;

        public static MissionPlanet ById(int id)
        {
            if (!IsValidId(id)) throw new ArgumentOutOfRangeException(nameof(id));
            return Planets[id - 1];
        }

        public static MissionPlanet ByScene(string sceneName)
        {
            foreach (var planet in Planets)
                if (string.Equals(planet.SceneName, sceneName, StringComparison.Ordinal)) return planet;
            return null;
        }

        public static bool IsMissionScene(string sceneName) => ByScene(sceneName) != null;
    }
}

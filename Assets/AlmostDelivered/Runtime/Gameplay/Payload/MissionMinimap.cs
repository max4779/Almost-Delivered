using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Gameplay.Payload
{
    public sealed class MissionMinimap : MonoBehaviour
    {
        public const float ContentPadding = 10f;
        [SerializeField] private List<RectTransform> routeSegments = new List<RectTransform>();
        [SerializeField] private List<RectTransform> checkpointMarkers = new List<RectTransform>();
        [SerializeField] private List<RectTransform> sideMissionIcons = new List<RectTransform>();
        [SerializeField] private List<RectTransform> fuelIcons = new List<RectTransform>();
        private readonly List<float> routeSegmentEndDistances = new List<float>();
        private readonly Dictionary<int, RectTransform> enemyIcons = new Dictionary<int, RectTransform>();
        private readonly List<int> staleEnemyIds = new List<int>();
        private readonly Dictionary<int, RectTransform> scoutIcons = new Dictionary<int, RectTransform>();
        private readonly List<int> staleScoutIds = new List<int>();

        [SerializeField] private Rect worldBounds;
        [SerializeField] private Transform player;
        [SerializeField] private Transform payload;
        [SerializeField] private PayloadMissionController mission;
        [SerializeField] private PayloadWaveSpawner waves;
        [SerializeField] private SideMissionDirector sideMissions;
        [SerializeField] private FuelDepotDirector fuelDepots;
        [SerializeField] private MissionCommanderDirector scoutDirector;
        [SerializeField] private bool showScoutsForDevelopment = true;
        [SerializeField] private RectTransform panel;
        [SerializeField] private RectTransform playerIcon;
        [SerializeField] private RectTransform payloadIcon;
        private RectTransform evacuationIcon;
        private RectTransform mainObjectiveArrow;
        private readonly RectTransform[] blockedExterior = new RectTransform[4];
        private Text mapHint;
        private PayloadRoutePlan routePlan;
        private Vector2 compactAnchor;
        private Vector2 compactPosition;
        private Vector2 compactSize;
        private int compactSiblingIndex;
        private Color compactBackgroundColor;
        private bool layoutSaved;
        private bool fullMapOpen;
        [SerializeField, Range(40f, 120f)] private float localMapWidth = 70f;

        private static readonly Color CurrentRouteColor = new Color(.2f, .85f, 1f, .95f);
        private static readonly Color FutureRouteColor = new Color(.15f, .38f, .48f, .28f);
        private static readonly Color CompletedRouteColor = new Color(.2f, .65f, .4f, .6f);
        private static readonly Color ActiveCheckpointColor = new Color(1f, .9f, .25f, 1f);
        private static readonly Color FutureCheckpointColor = new Color(.22f, .38f, .46f, .45f);
        private static readonly Color CompletedCheckpointColor = new Color(.2f, .8f, .35f, .85f);

        public int RouteSegmentCount => routeSegments.Count;
        public int CheckpointMarkerCount => checkpointMarkers.Count;
        public int EnemyIconCount => enemyIcons.Count;
        public int ScoutIconCount => scoutIcons.Count;
        public bool ShowScoutsForDevelopment => showScoutsForDevelopment;
        public RectTransform PlayerIcon => playerIcon;
        public RectTransform PayloadIcon => payloadIcon;
        public bool IsFullMapOpen => fullMapOpen;
        public Rect CurrentViewBounds => GetViewBounds();
        public Rect CompactViewBounds => GetCompactViewBounds();
        public RectTransform MainObjectiveArrow => mainObjectiveArrow;

        public void SetFullMapOpen(bool open)
        {
            if (panel == null || fullMapOpen == open) return;
            SaveCompactLayout();
            fullMapOpen = open;
            if (open)
            {
                var canvasRect = panel.parent as RectTransform;
                var availableHeight = canvasRect != null && canvasRect.rect.height > 0f
                    ? canvasRect.rect.height * .78f : 780f;
                var availableWidth = canvasRect != null && canvasRect.rect.width > 0f
                    ? canvasRect.rect.width * .78f : 780f;
                var height = Mathf.Min(availableHeight, availableWidth * worldBounds.height /
                    Mathf.Max(1f, worldBounds.width));
                var width = height * worldBounds.width / Mathf.Max(1f, worldBounds.height);
                panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
                panel.sizeDelta = new Vector2(width, height);
                panel.anchoredPosition = new Vector2(width * .5f, height * .5f);
                panel.SetAsLastSibling();
            }
            else
            {
                panel.anchorMin = panel.anchorMax = compactAnchor;
                panel.sizeDelta = compactSize;
                panel.anchoredPosition = compactPosition;
                panel.SetSiblingIndex(compactSiblingIndex);
            }
            var background = panel.GetComponent<Image>();
            if (background != null)
            {
                background.color = open
                    ? new Color(compactBackgroundColor.r, compactBackgroundColor.g,
                        compactBackgroundColor.b, .97f)
                    : compactBackgroundColor;
            }
            if (mapHint != null) mapHint.text = open ? "M CLOSE" : "M MAP";
            Refresh();
        }

        public void BindSideMissions(SideMissionDirector director)
        {
            foreach (var icon in sideMissionIcons) DestroyView(icon);
            sideMissionIcons.Clear();
            sideMissions = director;
            if (panel == null || director == null) return;
            for (var index = 0; index < director.Count; index++)
            {
                var commander = director.PlacementAt(index).kind == SideMissionKind.Commander;
                var icon = CreateIcon($"Side Mission {index + 1}",
                    commander ? new Color(1f, .45f, .18f) : new Color(.3f, 1f, .85f), 11f);
                sideMissionIcons.Add(icon);
            }
            Refresh();
        }

        public void BindFuelDepots(FuelDepotDirector director)
        {
            foreach (var icon in fuelIcons) DestroyView(icon);
            fuelIcons.Clear();
            fuelDepots = director;
            if (panel == null || director == null) return;
            for (var index = 0; index < director.Count; index++)
                fuelIcons.Add(CreateIcon($"Fuel Depot {index + 1}", new Color(.4f, 1f, .5f), 6f));
            Refresh();
        }

        public void BindScouts(MissionCommanderDirector director)
        {
            scoutDirector = director;
            Refresh();
        }

        public void SetScoutDebugVisibility(bool visible)
        {
            showScoutsForDevelopment = visible;
            Refresh();
        }

        public static Vector2 ProjectWorld(Vector3 worldPosition, Rect worldBounds, Rect minimapRect)
        {
            return ProjectWorldInsidePanel(worldPosition, worldBounds, minimapRect, 0f);
        }

        public static Vector2 ProjectWorldInsidePanel(Vector3 worldPosition, Rect worldBounds, Rect minimapRect, float padding = ContentPadding)
        {
            if (!IsFinitePositive(worldBounds.width) || !IsFinitePositive(worldBounds.height))
            {
                return minimapRect.center;
            }

            var contentRect = Inset(minimapRect, Mathf.Max(0f, padding));
            var normalizedX = Mathf.Clamp01((worldPosition.x - worldBounds.xMin) / worldBounds.width);
            var normalizedY = Mathf.Clamp01((worldPosition.z - worldBounds.yMin) / worldBounds.height);
            return new Vector2(
                Mathf.Lerp(contentRect.xMin, contentRect.xMax, normalizedX),
                Mathf.Lerp(contentRect.yMin, contentRect.yMax, normalizedY));
        }

        public void Configure(
            Rect bounds,
            PayloadRoutePlan route,
            Transform playerTarget,
            Transform payloadTarget,
            PayloadMissionController mission,
            PayloadWaveSpawner waveSpawner)
        {
            ClearViews();
            worldBounds = bounds;
            player = playerTarget;
            payload = payloadTarget;
            this.mission = mission;
            waves = waveSpawner;
            waves?.ConfigureReinforcementVisibility(this, bounds);
            routePlan = route;
            panel = GetComponent<RectTransform>();
            if (panel == null)
            {
                panel = gameObject.AddComponent<RectTransform>();
            }
            if (GetComponent<RectMask2D>() == null)
            {
                gameObject.AddComponent<RectMask2D>();
            }
            SaveCompactLayout();

            if (route != null)
            {
                BuildRoute(route);
            }

            playerIcon = CreateIcon("Player Icon", new Color(.25f, .9f, 1f, 1f), 10f);
            payloadIcon = CreateIcon("Payload Icon", new Color(1f, .75f, .15f, 1f), 12f);
            evacuationIcon = CreateIcon("Evacuation Site", new Color(1f, .25f, .72f, 1f), 15f);
            EnsureMapHint();
            Refresh();
        }

        private void OnEnable()
        {
            if (panel == null) panel = GetComponent<RectTransform>();
            if (waves != null && IsFinitePositive(worldBounds.width) &&
                IsFinitePositive(worldBounds.height))
                waves.ConfigureReinforcementVisibility(this, worldBounds);
        }

        private void Update()
        {
            if ((MissionPauseMenu.Instance == null || !MissionPauseMenu.Instance.IsOpen) &&
                Input.GetKeyDown(KeyCode.M)) SetFullMapOpen(!fullMapOpen);
            Refresh();
        }

        public void Refresh()
        {
            if (panel == null)
            {
                return;
            }
            EnsureRoutePlan();
            EnsureMapHint();

            // Existing generated scenes may predate the extraction marker. The field is
            // runtime-only, so recover an existing child or create one when needed.
            if (evacuationIcon == null)
                evacuationIcon = transform.Find("Evacuation Site") as RectTransform ??
                    CreateIcon("Evacuation Site", new Color(1f, .25f, .72f, 1f), 15f);

            var mapRect = panel.rect;
            var viewBounds = GetViewBounds();
            RefreshBlockedExterior(mapRect, viewBounds);
            RefreshRouteVisibility(mapRect, viewBounds);
            RefreshRouteColors();
            UpdateIcon(playerIcon, player, mapRect, viewBounds);
            UpdateIcon(payloadIcon, payload, mapRect, viewBounds);
            RefreshPayloadIcon();
            RefreshEvacuationIcon(mapRect, viewBounds);
            RefreshMainObjectiveArrow(mapRect, viewBounds);
            RefreshEnemyIcons(mapRect, viewBounds);
            RefreshScoutIcons(mapRect, viewBounds);
            for (var index = 0; index < sideMissionIcons.Count; index++)
            {
                var icon = sideMissionIcons[index];
                if (icon == null) continue;
                var placement = sideMissions.PlacementAt(index);
                var state = sideMissions.StateAt(index);
                var position = state == SideMissionState.Carrying && player != null ? player.position : placement.position;
                icon.gameObject.SetActive((state == SideMissionState.Available || state == SideMissionState.Carrying) &&
                    IsInside(position, viewBounds));
                icon.anchoredPosition = ProjectWorldInsidePanel(position, viewBounds, mapRect);
            }
            for (var index = 0; index < fuelIcons.Count; index++)
            {
                var icon = fuelIcons[index];
                if (icon == null || fuelDepots == null) continue;
                var position = fuelDepots.CarryingIndex == index && player != null
                    ? player.position : fuelDepots.PlacementAt(index).position;
                icon.gameObject.SetActive(!fuelDepots.IsCollected(index) && IsInside(position, viewBounds));
                icon.anchoredPosition = ProjectWorldInsidePanel(position, viewBounds, mapRect);
            }
        }

        public RectTransform GetEnemyIcon(int enemyId)
        {
            return enemyIcons.TryGetValue(enemyId, out var icon) ? icon : null;
        }

        private void BuildRoute(PayloadRoutePlan route)
        {
            var mapRect = panel.rect;
            var cumulativeDistance = 0f;
            for (var index = 1; index < route.Points.Count; index++)
            {
                var start = ProjectWorldInsidePanel(route.Points[index - 1], worldBounds, mapRect);
                var end = ProjectWorldInsidePanel(route.Points[index], worldBounds, mapRect);
                var segment = CreateIcon($"Route Segment {index}", new Color(.2f, .75f, .9f, .75f), 1f);
                var delta = end - start;
                segment.anchoredPosition = (start + end) * .5f;
                segment.sizeDelta = new Vector2(delta.magnitude, 3f);
                segment.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                routeSegments.Add(segment);
                cumulativeDistance += Vector3.Distance(route.Points[index - 1], route.Points[index]);
                routeSegmentEndDistances.Add(cumulativeDistance);
            }

            for (var index = 0; index < route.CheckpointDistances.Count; index++)
            {
                var marker = CreateIcon($"Checkpoint {index + 1}", new Color(1f, .9f, .25f, 1f), 7f);
                marker.anchoredPosition = ProjectWorldInsidePanel(route.EvaluateDistance(route.CheckpointDistances[index]), worldBounds, mapRect);
                checkpointMarkers.Add(marker);
            }

            var destination = CreateIcon("Destination", new Color(1f, .35f, .2f, 1f), 9f);
            destination.anchoredPosition = ProjectWorldInsidePanel(route.Destination, worldBounds, mapRect);
            checkpointMarkers.Add(destination);
        }

        private void EnsureRoutePlan()
        {
            if (routePlan == null && mission != null) routePlan = mission.RoutePlan;
            if (routePlan == null || routeSegmentEndDistances.Count == routeSegments.Count) return;
            routeSegmentEndDistances.Clear();
            var distance = 0f;
            for (var index = 1; index < routePlan.Points.Count; index++)
            {
                distance += Vector3.Distance(routePlan.Points[index - 1], routePlan.Points[index]);
                routeSegmentEndDistances.Add(distance);
            }
        }

        private void RefreshRouteColors()
        {
            if (routePlan == null)
            {
                return;
            }

            var snapshot = mission != null ? mission.Snapshot : default;
            var routeDistance = mission != null ? snapshot.RouteDistance : 0f;
            var nextCheckpointIndex = mission != null ? snapshot.NextCheckpointIndex : 0;
            var currentLegEnd = nextCheckpointIndex < routePlan.CheckpointDistances.Count
                ? routePlan.CheckpointDistances[nextCheckpointIndex]
                : routePlan.TotalLength;

            for (var index = 0; index < routeSegments.Count; index++)
            {
                var image = routeSegments[index] != null ? routeSegments[index].GetComponent<Image>() : null;
                if (image == null)
                {
                    continue;
                }

                var startDistance = index == 0 ? 0f : routeSegmentEndDistances[index - 1];
                var endDistance = routeSegmentEndDistances[index];
                image.color = endDistance <= routeDistance + .001f
                    ? CompletedRouteColor
                    : startDistance < currentLegEnd
                        ? CurrentRouteColor
                        : FutureRouteColor;
            }

            for (var index = 0; index < checkpointMarkers.Count; index++)
            {
                var image = checkpointMarkers[index] != null ? checkpointMarkers[index].GetComponent<Image>() : null;
                if (image == null)
                {
                    continue;
                }

                var completed = index < nextCheckpointIndex ||
                                snapshot.Phase == PayloadMissionPhase.Completed;
                image.color = completed
                    ? CompletedCheckpointColor
                    : index == nextCheckpointIndex
                        ? ActiveCheckpointColor
                        : FutureCheckpointColor;
            }
        }

        private void RefreshRouteVisibility(Rect mapRect, Rect viewBounds)
        {
            var revealRoute = routePlan != null && (mission == null ||
                              (mission.Snapshot.Phase != PayloadMissionPhase.EvacuationTravel &&
                               mission.Snapshot.Phase != PayloadMissionPhase.EvacuationDefense &&
                               mission.Snapshot.Phase != PayloadMissionPhase.Escaped &&
                               mission.Snapshot.Phase != PayloadMissionPhase.Deploying &&
                               mission.Snapshot.Phase != PayloadMissionPhase.Recovering &&
                               mission.Snapshot.Phase != PayloadMissionPhase.Activating));
            if (routePlan == null) return;
            for (var index = 0; index < routeSegments.Count; index++)
            {
                var segment = routeSegments[index];
                if (segment == null) continue;
                var start = routePlan.Points[index];
                var end = routePlan.Points[index + 1];
                var visible = revealRoute && ClipSegment(viewBounds, ref start, ref end);
                if (visible)
                {
                    var from = ProjectWorldInsidePanel(start, viewBounds, mapRect);
                    var to = ProjectWorldInsidePanel(end, viewBounds, mapRect);
                    var delta = to - from;
                    segment.anchoredPosition = (from + to) * .5f;
                    segment.sizeDelta = new Vector2(delta.magnitude, 3f);
                    segment.localRotation = Quaternion.Euler(0f, 0f,
                        Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                }
                segment.gameObject.SetActive(visible);
            }

            for (var index = 0; index < checkpointMarkers.Count; index++)
            {
                var marker = checkpointMarkers[index];
                if (marker == null) continue;
                var position = index < routePlan.CheckpointDistances.Count
                    ? routePlan.EvaluateDistance(routePlan.CheckpointDistances[index])
                    : routePlan.Destination;
                var visible = revealRoute && IsInside(position, viewBounds);
                if (visible) marker.anchoredPosition = ProjectWorldInsidePanel(position, viewBounds, mapRect);
                marker.gameObject.SetActive(visible);
            }
        }

        private void RefreshEvacuationIcon(Rect mapRect, Rect viewBounds)
        {
            if (evacuationIcon == null) return;
            var phase = mission != null ? mission.Snapshot.Phase : PayloadMissionPhase.Deploying;
            var visible = (phase == PayloadMissionPhase.EvacuationTravel ||
                           phase == PayloadMissionPhase.EvacuationDefense) &&
                          IsInside(mission.EvacuationTarget, viewBounds);
            evacuationIcon.gameObject.SetActive(visible);
            if (!visible) return;
            evacuationIcon.anchoredPosition = ProjectWorldInsidePanel(
                mission.EvacuationTarget, viewBounds, mapRect);
        }

        private void RefreshMainObjectiveArrow(Rect mapRect, Rect viewBounds)
        {
            if (!TryGetMainObjective(out var target) || fullMapOpen || player == null ||
                IsInside(target, viewBounds))
            {
                if (mainObjectiveArrow != null) mainObjectiveArrow.gameObject.SetActive(false);
                return;
            }
            EnsureMainObjectiveArrow();
            var origin = ProjectWorldInsidePanel(player.position, viewBounds, mapRect);
            var content = Inset(mapRect, ContentPadding);
            var direction = new Vector2(
                (target.x - player.position.x) * content.width / viewBounds.width,
                (target.z - player.position.z) * content.height / viewBounds.height);
            if (direction.sqrMagnitude < .001f) direction = Vector2.up;
            var edge = Inset(mapRect, ContentPadding + 18f);
            var maxX = direction.x > 0f ? (edge.xMax - origin.x) / direction.x :
                direction.x < 0f ? (edge.xMin - origin.x) / direction.x : float.PositiveInfinity;
            var maxY = direction.y > 0f ? (edge.yMax - origin.y) / direction.y :
                direction.y < 0f ? (edge.yMin - origin.y) / direction.y : float.PositiveInfinity;
            mainObjectiveArrow.anchoredPosition = origin + direction *
                Mathf.Max(0f, Mathf.Min(maxX, maxY));
            mainObjectiveArrow.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            mainObjectiveArrow.gameObject.SetActive(true);
        }

        private bool TryGetMainObjective(out Vector3 target)
        {
            target = default;
            if (mission != null)
            {
                var phase = mission.Snapshot.Phase;
                if (phase == PayloadMissionPhase.Completed || phase == PayloadMissionPhase.Failed ||
                    phase == PayloadMissionPhase.Escaped) return false;
                if (phase == PayloadMissionPhase.EvacuationTravel ||
                    phase == PayloadMissionPhase.EvacuationDefense)
                {
                    target = mission.EvacuationTarget;
                    return true;
                }
                if (phase == PayloadMissionPhase.Escorting && mission.Snapshot.IsOutOfFuel &&
                    fuelDepots != null && fuelDepots.CarryingIndex < 0 && player != null)
                {
                    var bestDistance = float.PositiveInfinity;
                    for (var index = 0; index < fuelDepots.Count; index++)
                    {
                        if (fuelDepots.IsCollected(index)) continue;
                        var candidate = fuelDepots.PlacementAt(index).position;
                        var distance = (candidate - player.position).sqrMagnitude;
                        if (distance >= bestDistance) continue;
                        bestDistance = distance;
                        target = candidate;
                    }
                    if (bestDistance < float.PositiveInfinity) return true;
                }
            }
            if (payload == null) return false;
            target = payload.position;
            return true;
        }

        private void EnsureMainObjectiveArrow()
        {
            if (mainObjectiveArrow != null) return;
            mainObjectiveArrow = transform.Find("Main Objective Direction") as RectTransform;
            if (mainObjectiveArrow != null) return;
            var root = new GameObject("Main Objective Direction", typeof(RectTransform));
            mainObjectiveArrow = root.GetComponent<RectTransform>();
            mainObjectiveArrow.SetParent(transform, false);
            mainObjectiveArrow.anchorMin = mainObjectiveArrow.anchorMax = panel.pivot;
            mainObjectiveArrow.pivot = new Vector2(.5f, .5f);
            mainObjectiveArrow.sizeDelta = new Vector2(30f, 30f);
            CreateDirectionBar("Glow left", new Vector2(-8f, -3f),
                new Vector2(4f, 20f), -25f, .08f);
            CreateDirectionBar("Glow right", new Vector2(8f, -3f),
                new Vector2(4f, 20f), 25f, .08f);
            CreateDirectionBar("Glow center", new Vector2(0f, -4f),
                new Vector2(7f, 23f), 0f, .16f);
            CreateDirectionBar("Arrow stem", new Vector2(0f, -1f),
                new Vector2(3f, 14f), 0f, 1f);
            CreateDirectionBar("Arrow left", new Vector2(-4f, 5f),
                new Vector2(3f, 10f), -45f, 1f);
            CreateDirectionBar("Arrow right", new Vector2(4f, 5f),
                new Vector2(3f, 10f), 45f, 1f);
        }

        private void CreateDirectionBar(string label, Vector2 position, Vector2 size,
            float angle, float alpha)
        {
            var bar = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = bar.GetComponent<RectTransform>();
            rect.SetParent(mainObjectiveArrow, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            var image = bar.GetComponent<Image>();
            image.color = new Color(1f, .88f, .3f, alpha);
            image.raycastTarget = false;
        }

        private void EnsureMapHint()
        {
            if (mapHint != null) return;
            var existing = transform.Find("Map Toggle Hint");
            if (existing != null) mapHint = existing.GetComponent<Text>();
            if (mapHint != null) return;
            var hint = new GameObject("Map Toggle Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = hint.GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-14f, -9f);
            rect.sizeDelta = new Vector2(100f, 20f);
            mapHint = hint.GetComponent<Text>();
            mapHint.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            mapHint.fontSize = 14;
            mapHint.alignment = TextAnchor.UpperRight;
            mapHint.color = new Color(.8f, .9f, 1f, .9f);
            mapHint.raycastTarget = false;
            mapHint.text = fullMapOpen ? "M CLOSE" : "M MAP";
        }

        private void RefreshBlockedExterior(Rect mapRect, Rect viewBounds)
        {
            EnsureBlockedExterior();
            if (fullMapOpen)
            {
                foreach (var band in blockedExterior) band.gameObject.SetActive(false);
                return;
            }

            var content = Inset(mapRect, ContentPadding);
            var west = content.xMin + (worldBounds.xMin - viewBounds.xMin) /
                       viewBounds.width * content.width;
            var east = content.xMin + (worldBounds.xMax - viewBounds.xMin) /
                       viewBounds.width * content.width;
            var south = content.yMin + (worldBounds.yMin - viewBounds.yMin) /
                        viewBounds.height * content.height;
            var north = content.yMin + (worldBounds.yMax - viewBounds.yMin) /
                        viewBounds.height * content.height;
            SetExteriorBand(blockedExterior[0], mapRect.xMin, mapRect.yMin,
                Mathf.Clamp(west, mapRect.xMin, mapRect.xMax), mapRect.yMax);
            SetExteriorBand(blockedExterior[1], Mathf.Clamp(east, mapRect.xMin, mapRect.xMax),
                mapRect.yMin, mapRect.xMax, mapRect.yMax);
            SetExteriorBand(blockedExterior[2], mapRect.xMin, mapRect.yMin,
                mapRect.xMax, Mathf.Clamp(south, mapRect.yMin, mapRect.yMax));
            SetExteriorBand(blockedExterior[3], mapRect.xMin,
                Mathf.Clamp(north, mapRect.yMin, mapRect.yMax),
                mapRect.xMax, mapRect.yMax);
        }

        private void EnsureBlockedExterior()
        {
            var names = new[] { "Impassable West", "Impassable East",
                "Impassable South", "Impassable North" };
            for (var index = 0; index < blockedExterior.Length; index++)
            {
                if (blockedExterior[index] != null) continue;
                blockedExterior[index] = transform.Find(names[index]) as RectTransform ??
                    CreateIcon(names[index], new Color(.2f, .23f, .17f, .94f), 1f);
                blockedExterior[index].SetAsFirstSibling();
            }
        }

        private static void SetExteriorBand(RectTransform band, float xMin, float yMin,
            float xMax, float yMax)
        {
            var width = Mathf.Max(0f, xMax - xMin);
            var height = Mathf.Max(0f, yMax - yMin);
            band.gameObject.SetActive(width > .5f && height > .5f);
            band.anchoredPosition = new Vector2((xMin + xMax) * .5f, (yMin + yMax) * .5f);
            band.sizeDelta = new Vector2(width, height);
        }

        private void SaveCompactLayout()
        {
            if (layoutSaved || panel == null) return;
            compactAnchor = panel.anchorMin;
            compactPosition = panel.anchoredPosition;
            compactSize = panel.sizeDelta;
            compactSiblingIndex = panel.GetSiblingIndex();
            var background = panel.GetComponent<Image>();
            if (background != null) compactBackgroundColor = background.color;
            layoutSaved = true;
        }

        private Rect GetViewBounds()
        {
            return fullMapOpen ? worldBounds : GetCompactViewBounds();
        }

        private Rect GetCompactViewBounds()
        {
            if (player == null || panel == null ||
                !IsFinitePositive(worldBounds.width) || !IsFinitePositive(worldBounds.height))
                return worldBounds;
            var width = Mathf.Clamp(localMapWidth, 40f, 120f);
            var height = width * Mathf.Max(1f, panel.rect.height) /
                         Mathf.Max(1f, panel.rect.width);
            return new Rect(player.position.x - width * .5f,
                player.position.z - height * .5f, width, height);
        }

        private static bool IsInside(Vector3 position, Rect bounds)
        {
            return bounds.Contains(new Vector2(position.x, position.z));
        }

        private static bool ClipSegment(Rect bounds, ref Vector3 start, ref Vector3 end)
        {
            var delta = end - start;
            var first = 0f;
            var last = 1f;
            if (!ClipAxis(-delta.x, start.x - bounds.xMin, ref first, ref last) ||
                !ClipAxis(delta.x, bounds.xMax - start.x, ref first, ref last) ||
                !ClipAxis(-delta.z, start.z - bounds.yMin, ref first, ref last) ||
                !ClipAxis(delta.z, bounds.yMax - start.z, ref first, ref last)) return false;
            var original = start;
            start = original + delta * first;
            end = original + delta * last;
            return true;
        }

        private static bool ClipAxis(float direction, float offset, ref float first, ref float last)
        {
            if (Mathf.Abs(direction) < .0001f) return offset >= 0f;
            var boundary = offset / direction;
            if (direction < 0f) first = Mathf.Max(first, boundary);
            else last = Mathf.Min(last, boundary);
            return first <= last;
        }

        private void RefreshPayloadIcon()
        {
            if (payloadIcon == null)
            {
                return;
            }

            var recovering = mission != null &&
                             (mission.Snapshot.Phase == PayloadMissionPhase.Deploying ||
                              mission.Snapshot.Phase == PayloadMissionPhase.Recovering ||
                              mission.Snapshot.Phase == PayloadMissionPhase.Activating);
            payloadIcon.sizeDelta = Vector2.one * (recovering ? 16f : 12f);
            var image = payloadIcon.GetComponent<Image>();
            if (image != null)
            {
                image.color = recovering
                    ? new Color(1f, .28f, .12f, 1f)
                    : new Color(1f, .75f, .15f, 1f);
            }
        }

        private void RefreshEnemyIcons(Rect mapRect, Rect viewBounds)
        {
            staleEnemyIds.Clear();
            foreach (var pair in enemyIcons)
            {
                staleEnemyIds.Add(pair.Key);
            }

            if (waves != null)
            {
                foreach (var enemy in waves.LivingEnemies)
                {
                    if (enemy == null || enemy.IsDefeated)
                    {
                        continue;
                    }

                    staleEnemyIds.Remove(enemy.EnemyId);
                    if (!enemyIcons.TryGetValue(enemy.EnemyId, out var icon))
                    {
                        icon = CreateIcon($"Enemy {enemy.EnemyId}", new Color(1f, .2f, .2f, 1f), 6f);
                        enemyIcons.Add(enemy.EnemyId, icon);
                    }

                    icon.gameObject.SetActive(IsInside(enemy.transform.position, viewBounds));
                    icon.anchoredPosition = ProjectWorldInsidePanel(enemy.transform.position, viewBounds, mapRect);
                }
            }

            foreach (var enemyId in staleEnemyIds)
            {
                var icon = enemyIcons[enemyId];
                enemyIcons.Remove(enemyId);
                DestroyView(icon);
            }
        }

        private void RefreshScoutIcons(Rect mapRect, Rect viewBounds)
        {
            staleScoutIds.Clear();
            foreach (var pair in scoutIcons) staleScoutIds.Add(pair.Key);
            if (showScoutsForDevelopment && scoutDirector != null)
            {
                foreach (var scout in scoutDirector.Scouts)
                {
                    if (scout == null || scout.IsDefeated) continue;
                    staleScoutIds.Remove(scout.ReporterId);
                    if (!scoutIcons.TryGetValue(scout.ReporterId, out var icon))
                    {
                        icon = CreateIcon($"Scout {scout.ReporterId}",
                            new Color(.92f, .38f, 1f, 1f), 9f);
                        scoutIcons.Add(scout.ReporterId, icon);
                    }
                    icon.gameObject.SetActive(IsInside(scout.transform.position, viewBounds));
                    icon.anchoredPosition = ProjectWorldInsidePanel(
                        scout.transform.position, viewBounds, mapRect);
                }
            }
            foreach (var reporterId in staleScoutIds)
            {
                var icon = scoutIcons[reporterId];
                scoutIcons.Remove(reporterId);
                DestroyView(icon);
            }
        }

        private void UpdateIcon(RectTransform icon, Transform target, Rect mapRect, Rect viewBounds)
        {
            if (icon == null)
            {
                return;
            }

            var visible = target != null && IsInside(target.position, viewBounds);
            icon.gameObject.SetActive(visible);
            if (visible)
            {
                icon.anchoredPosition = ProjectWorldInsidePanel(target.position, viewBounds, mapRect);
            }
        }

        private RectTransform CreateIcon(string viewName, Color color, float size)
        {
            var iconObject = new GameObject(viewName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var icon = iconObject.GetComponent<RectTransform>();
            icon.SetParent(transform, false);
            icon.anchorMin = icon.anchorMax = panel != null ? panel.pivot : new Vector2(.5f, .5f);
            icon.pivot = new Vector2(.5f, .5f);
            icon.sizeDelta = Vector2.one * size;
            var image = iconObject.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return icon;
        }

        private void ClearViews()
        {
            foreach (var segment in routeSegments)
            {
                DestroyView(segment);
            }

            foreach (var marker in checkpointMarkers)
            {
                DestroyView(marker);
            }

            foreach (var icon in enemyIcons.Values)
            {
                DestroyView(icon);
            }
            foreach (var icon in scoutIcons.Values)
                DestroyView(icon);

            foreach (var icon in sideMissionIcons)
                DestroyView(icon);
            foreach (var icon in fuelIcons)
                DestroyView(icon);

            DestroyView(playerIcon);
            DestroyView(payloadIcon);
            DestroyView(evacuationIcon);
            DestroyView(mainObjectiveArrow);
            foreach (var band in blockedExterior) DestroyView(band);
            DestroyView(mapHint != null ? mapHint.rectTransform : null);
            routeSegments.Clear();
            checkpointMarkers.Clear();
            routeSegmentEndDistances.Clear();
            enemyIcons.Clear();
            scoutIcons.Clear();
            sideMissionIcons.Clear();
            fuelIcons.Clear();
            playerIcon = null;
            payloadIcon = null;
            evacuationIcon = null;
            mainObjectiveArrow = null;
            for (var index = 0; index < blockedExterior.Length; index++)
                blockedExterior[index] = null;
            mapHint = null;
        }

        private static void DestroyView(RectTransform view)
        {
            if (view == null)
            {
                return;
            }

            view.gameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(view.gameObject);
            }
            else
            {
                DestroyImmediate(view.gameObject);
            }
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static Rect Inset(Rect rect, float padding)
        {
            if (rect.width <= padding * 2f || rect.height <= padding * 2f)
            {
                return new Rect(rect.center, Vector2.zero);
            }

            return Rect.MinMaxRect(
                rect.xMin + padding,
                rect.yMin + padding,
                rect.xMax - padding,
                rect.yMax - padding);
        }
    }
}

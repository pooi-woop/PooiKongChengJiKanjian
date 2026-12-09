using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;
using PooiKongChengJi;

namespace PooiKongChengJiKanjian
{
    /// <summary>
    /// 空城计:看破 (Empty Fort: Discernment) —— 拓展模组
    /// =====================================================
    /// 当纪念碑任务规模超过阈值（默认 13x13）时，委托派系会派访客来实地验收。
    /// 访客闲逛到建筑内部时必被看破！
    ///   · 低好感（<30）：派"验收团"（相当于袭击点数人数的访客），发现即转为袭击
    ///   · 高好感（>=30）：只派 5 人，发现后撤离
    /// 访客可交互：行贿（50% 概率访客离开，任务不失败）
    ///           歌舞表演（需谒见厅，50% 概率成功）
    /// </summary>
    [StaticConstructorOnStartup]
    public static class KanjianAssets
    {
        public static Texture2D iconBribe;
        public static Texture2D iconPerformance;

        static KanjianAssets()
        {
            new Harmony("pooiwoop.kongchengji.kanjian").PatchAll(Assembly.GetExecutingAssembly());
            iconBribe = MakeBribeIcon();
            iconPerformance = MakePerformanceIcon();
        }

        /// <summary>行贿图标：一枚金币。</summary>
        private static Texture2D MakeBribeIcon()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var cols = new Color[size * size];
            Color gold = new Color(0.95f, 0.75f, 0.15f, 1f);
            int cx = size / 2, cy = size / 2, r = 22;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = x - cx, dy = y - cy;
                    bool onCircle = dx * dx + dy * dy <= r * r;
                    cols[y * size + x] = onCircle ? gold : Color.clear;
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        /// <summary>歌舞图标：音符。</summary>
        private static Texture2D MakePerformanceIcon()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var cols = new Color[size * size];
            Color note = new Color(0.9f, 0.4f, 0.6f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onNote = false;
                    // 两个简易音符形状
                    if (x >= 20 && x <= 28 && y >= 16 && y <= 48) onNote = true;
                    if (x >= 36 && x <= 44 && y >= 20 && y <= 52) onNote = true;
                    if (onNote && x >= 20 && x <= 24 && y >= 16 && y <= 20) onNote = false;
                    if (onNote && x >= 36 && x <= 40 && y >= 20 && y <= 24) onNote = false;
                    cols[y * size + x] = onNote ? note : Color.clear;
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }
    }

    // ======================================================================
    // Harmony 补丁：拦截原版 TryDiscover。
    // 启用看破后强制取消本体"保护期内每天被发现概率"逻辑：
    // 访客到达概率成为唯一的看破来源，对所有空城计纪念碑生效。
    // ======================================================================
    [HarmonyPatch]
    public static class Patch_TryDiscover
    {
        static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(GameComponent_KongChengJi),
                "TryDiscover",
                new Type[] { typeof(MarkerState), typeof(MonumentMarker), typeof(Quest) }
            );
        }

        static bool Prefix(MarkerState s, MonumentMarker m, Quest q)
        {
            var kanjian = Current.Game?.GetComponent<GameComponent_Kanjian>();
            if (kanjian == null) return true;
            var settings = KanjianMod.settings;
            if (settings == null) return true;

            // 无论纪念碑大小，都用访客看破机制；原版每日被发现概率永不执行。
            kanjian.TrySpawnVisitors(s, m, q);
            return false; // 跳过原版 TryDiscover（强制取消原版随机发现）
        }
    }

    // ======================================================================
    // Harmony 补丁：隐藏本体设置里的"保护期内每天被发现概率"滑条。
    // 只改看破模组，不修改本体：拦截本体的设置窗口，重绘一版去掉该滑条的界面。
    // 注意：若本体的设置窗口新增条目，需在此同步维护。
    // ======================================================================
    [HarmonyPatch(typeof(KongChengJiMod), "DoSettingsWindowContents")]
    public static class Patch_HideBaseDiscoverChanceSetting
    {
        static bool Prefix(Rect inRect)
        {
            KongChengJiSettings settings = KongChengJiMod.settings;
            if (settings == null)
            {
                return true; // 本体未加载，不拦截
            }

            // 重绘本体设置窗口（隐藏"每天被发现概率"，其余设置保持一致）
            DrawBaseSettingsWindow(inRect, settings);
            return false; // 跳过本体的绘制
        }

        private static void DrawBaseSettingsWindow(Rect inRect, KongChengJiSettings settings)
        {
            Listing_Standard ls = new Listing_Standard();
            ls.Begin(inRect);

            ls.Label("KCJ_Settings_ResearchCost".Translate(settings.researchCost));
            settings.researchCost = (int)ls.Slider(settings.researchCost, 0, 1000);

            ls.Gap(12f);
            ls.Label("KCJ_Settings_GoodwillLoss".Translate(settings.goodwillLoss));
            settings.goodwillLoss = (int)ls.Slider(settings.goodwillLoss, 1, 100);

            // 看破启用：本体的"保护期内每天被发现概率"已被访客看破取代，此处不再显示。
            ls.Gap(8f);
            ls.Label("KCJK_Settings_BaseDiscoverHidden_Note".Translate());

            ls.Gap(16f);
            ls.Label("KCJ_Settings_BlameShift_Title".Translate());
            ls.Gap(4f);
            ls.Label("KCJ_Settings_BlameShift_Percent".Translate(settings.blameShiftPercent.ToString("0.##")));
            settings.blameShiftPercent = ls.Slider(settings.blameShiftPercent, 0f, 100f);
            ls.Label("KCJ_Settings_BlameShift_Desc".Translate());

            ls.Gap(16f);
            ls.Label("KCJ_Settings_Boost_Title".Translate());
            ls.CheckboxLabeled("KCJ_Settings_Boost_Checkbox".Translate(), ref settings.boostMonumentQuests);
            if (settings.boostMonumentQuests)
            {
                ls.Label("KCJ_Settings_Boost_Multiplier".Translate(settings.boostMonumentMultiplier.ToString("0.##")));
                settings.boostMonumentMultiplier = ls.Slider(settings.boostMonumentMultiplier, 1f, 50f);
            }

            ls.Gap(16f);
            ls.Label("KCJ_Settings_Ritual_Title".Translate());
            ls.Label("KCJ_Settings_Ritual_Desc".Translate());
            ls.Gap(4f);
            settings.ritualMonumentChancePercent = ls.SliderLabeled(
                "KCJ_Settings_Ritual_Chance".Translate(settings.ritualMonumentChancePercent.ToString("0.##")),
                settings.ritualMonumentChancePercent, 0f, 100f,
                tooltip: "KCJ_Settings_Ritual_Tooltip".Translate());

            ls.Gap(16f);
            ls.Label("KCJ_Settings_Propaganda_Title".Translate());
            ls.Gap(4f);
            settings.propagandaDurationHours = ls.SliderLabeled(
                "KCJ_Settings_Propaganda_Duration".Translate(settings.propagandaDurationHours.ToString("F1")),
                settings.propagandaDurationHours, 0.5f, 12f,
                tooltip: "KCJ_Settings_Propaganda_Duration_Tooltip".Translate());
            ls.Label("KCJ_Settings_Propaganda_Cooldown".Translate(settings.propagandaCooldownDays));
            settings.propagandaCooldownDays = (int)ls.Slider(settings.propagandaCooldownDays, 1, 30);

            ls.Gap(16f);
            ls.Label("KCJ_Settings_Note".Translate());
            ls.End();

            // 与本体一致：设置改动后实时同步到对应 Def
            KongChengJiHelpers.ApplyResearchCost();
            KongChengJiHelpers.ApplyMonumentBoost();
        }
    }

    // ======================================================================
    // 共享：行贿/歌舞 Gizmo 构建（纪念碑按钮 与 访客点击 gizmo 共用）
    // ======================================================================
    public static class KanjianGizmos
    {
        /// <summary>歌舞表演科技是否已解锁（后置科技，需先研究本体空城计）。</summary>
        public static bool PerformanceTechResearched
        {
            get
            {
                var tech = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("KCJK_PerformanceTech");
                return tech != null && tech.IsFinished;
            }
        }

        public static Command_Action MakeBribeGizmo(MonumentMarker marker, VisitorGroupState group)
        {
            bool inProgress = group != null && group.briberPawnId >= 0; // 已派人前往，等待结算
            return new Command_Action
            {
                icon = KanjianAssets.iconBribe,
                defaultLabel = "KCJK_Bribe_Label".Translate(),
                defaultDesc = inProgress
                    ? "KCJK_Bribe_InProgress".Translate()
                    : "KCJK_Bribe_Desc".Translate(BribeCost.For(group)),
                disabledReason = inProgress ? "KCJK_Bribe_InProgress".Translate() : null,
                Disabled = inProgress,
                action = () => Find.WindowStack.Add(new Dialog_Bribe(marker, group))
            };
        }

        public static Command_Action MakePerformanceGizmo(MonumentMarker marker, VisitorGroupState group)
        {
            // 后置科技解锁：未研究「歌舞表演」科技时，按钮置为禁用并给出说明
            if (!PerformanceTechResearched)
            {
                return new Command_Action
                {
                    icon = KanjianAssets.iconPerformance,
                    defaultLabel = "KCJK_Performance_Label".Translate(),
                    defaultDesc = "KCJK_Performance_Desc".Translate(),
                    disabledReason = "KCJK_Performance_Locked_Tech".Translate(),
                    Disabled = true,
                    action = () => { }
                };
            }

            return new Command_Action
            {
                icon = KanjianAssets.iconPerformance,
                defaultLabel = "KCJK_Performance_Label".Translate(),
                defaultDesc = "KCJK_Performance_Desc".Translate(),
                action = () =>
                {
                    // 检查是否有谒见厅（Throne）
                    if (!HasThroneRoom())
                    {
                        Messages.Message("KCJK_NoThroneRoom".Translate(), MessageTypeDefOf.RejectInput);
                        return;
                    }
                    Find.WindowStack.Add(new Dialog_Performance(marker, group));
                }
            };
        }

        private static bool HasThroneRoom()
        {
            if (!ModsConfig.RoyaltyActive) return false;
            Map map = Find.CurrentMap;
            if (map == null) return false;
            foreach (Thing thing in map.listerThings.ThingsOfDef(ThingDefOf.Throne))
            {
                if (thing.Spawned && !thing.Destroyed)
                {
                    Room room = thing.GetRoom(RegionType.Set_Passable);
                    if (room != null && room.Role == RoomRoleDefOf.ThroneRoom)
                        return true;
                    // 只要有王座就算，不必严格是谒见厅房间
                    return true;
                }
            }
            return false;
        }
    }

    // ======================================================================
    // Harmony 补丁：在纪念碑 Gizmo 上添加行贿/歌舞按钮（有活跃访客时，到达即可）
    // ======================================================================
    [HarmonyPatch(typeof(MonumentMarker), "GetGizmos")]
    public static class Patch_MonumentGizmos
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, MonumentMarker __instance)
        {
            foreach (Gizmo gizmo in __result)
            {
                yield return gizmo;
            }

            var kanjian = Current.Game?.GetComponent<GameComponent_Kanjian>();
            if (kanjian == null || __instance == null) yield break;

            // 有活跃访客组关联此纪念碑即可（不再要求已败露）
            var group = kanjian.GetVisitorGroup(__instance);
            if (group == null) yield break;

            yield return KanjianGizmos.MakeBribeGizmo(__instance, group);
            yield return KanjianGizmos.MakePerformanceGizmo(__instance, group);
        }
    }

    // ======================================================================
    // Harmony 补丁：访客头顶显示可交互的 "?"（复用原版 ShouldShowQuestionMark 机制）
    // 原版只在 CanTradeNow 时显示，验收团/战斗分组访客看不到；这里强制对看破访客显示。
    // ======================================================================
    [HarmonyPatch(typeof(Pawn), "ShouldShowQuestionMark")]
    public static class Patch_ShouldShowQuestionMark
    {
        static void Postfix(Pawn __instance, ref bool __result)
        {
            if (__result) return;
            var comp = Current.Game?.GetComponent<GameComponent_Kanjian>();
            if (comp == null) return;
            if (comp.IsActiveVisitorPawn(__instance)) __result = true;
        }
    }

    // ======================================================================
    // Harmony 补丁：点击（选中）访客后，把行贿/歌舞按钮加到底部 gizmo 栏
    // ======================================================================
    [HarmonyPatch(typeof(Pawn), "GetGizmos")]
    public static class Patch_PawnGizmos
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
        {
            foreach (Gizmo gizmo in __result)
            {
                yield return gizmo;
            }

            var comp = Current.Game?.GetComponent<GameComponent_Kanjian>();
            if (comp == null) yield break;
            if (__instance == null || !__instance.Spawned || __instance.Destroyed
                || __instance.RaceProps == null || !__instance.RaceProps.Humanlike) yield break;

            var group = comp.GetVisitorGroupForPawn(__instance);
            if (group == null) yield break;

            var marker = comp.GetMarkerForGroup(group);
            if (marker == null) yield break;

            yield return KanjianGizmos.MakeBribeGizmo(marker, group);
            yield return KanjianGizmos.MakePerformanceGizmo(marker, group);
        }
    }

    // ======================================================================
    // 访客组状态（持久化）
    // ======================================================================
    public class VisitorGroupState : IExposable
    {
        public int monumentId;
        public List<int> pawnIds = new List<int>();
        public string factionDefName;
        public bool discovered;
        public bool isHostileFaction; // 是否是低好感派系（验收团）
        public int arrivalTick;
        public bool bribedOrPerformed; // 是否已行贿/歌舞（防止重复）
        public int briberPawnId = -1;  // 正在前往行贿的行贿者 thingIDNumber（-1 = 未在行贿）
        public float questPoints;      // 关联任务点数（用于按点数动态计费行贿金额）

        // 运行时缓存（不写入存档）：避免每 250 tick 都重新计算草图包围盒
        public Sketch cachedSketch;
        public IntVec3 cachedMarkerPos;
        public CellRect cachedInteriorRect;

        public void ExposeData()
        {
            Scribe_Values.Look(ref monumentId, "monumentId", 0);
            Scribe_Collections.Look(ref pawnIds, "pawnIds", LookMode.Value);
            if (pawnIds == null) pawnIds = new List<int>();
            Scribe_Values.Look(ref factionDefName, "factionDefName", null);
            Scribe_Values.Look(ref discovered, "discovered", false);
            Scribe_Values.Look(ref isHostileFaction, "isHostileFaction", false);
            Scribe_Values.Look(ref arrivalTick, "arrivalTick", 0);
            Scribe_Values.Look(ref bribedOrPerformed, "bribedOrPerformed", false);
            Scribe_Values.Look(ref briberPawnId, "briberPawnId", -1);
            Scribe_Values.Look(ref questPoints, "questPoints", 0f);
        }
    }

    // ======================================================================
    // GameComponent：主逻辑
    // ======================================================================
    public class GameComponent_Kanjian : GameComponent
    {
        public List<VisitorGroupState> visitorGroups = new List<VisitorGroupState>();

        // 运行时查找缓存：每 250 tick 只重建一次，避免为每个访客/每组扫描全图
        private readonly Dictionary<int, Pawn> pawnLookup = new Dictionary<int, Pawn>();
        private readonly Dictionary<int, MonumentMarker> markerLookup = new Dictionary<int, MonumentMarker>();

        public GameComponent_Kanjian(Game game) { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref visitorGroups, "visitorGroups", LookMode.Deep);
            if (visitorGroups == null) visitorGroups = new List<VisitorGroupState>();
        }

        // ---------- 核心：访客生成 ----------

        public void TrySpawnVisitors(MarkerState s, MonumentMarker m, Quest q)
        {
            float chance = (KanjianMod.settings?.visitorChancePercent ?? 5f) / 100f;
            if (chance <= 0f || !Rand.Chance(chance)) return;

            // 获取派系
            Faction faction = GetQuestFaction(q);
            if (faction == null) return;

            // 检查是否已有访客组
            if (visitorGroups.Any(g => g.monumentId == m.thingIDNumber)) return;

            Map map = m.Map;
            if (map == null) return;

            bool isHostile = faction.PlayerGoodwill < KanjianMod.settings.lowGoodwillThreshold;

            // 生成访客
            List<Pawn> pawns = GenerateVisitors(faction, m, isHostile);
            if (pawns == null || pawns.Count == 0) return;

            // 在地图边缘生成访客：选一个真正可用的入口单元格（优先靠近道路），
            // 而不是 RandomEdgeCell 那种可能落在边角地形里、玩家看不到的位置。
            IntVec3 entryCell;
            if (!RCellFinder.TryFindRandomPawnEntryCell(out entryCell, map, CellFinder.EdgeRoadChance_Neutral))
            {
                entryCell = CellFinder.RandomEdgeCell(map);
            }

            foreach (Pawn pawn in pawns)
            {
                // 补齐商人/访客等动态组件，确保生成后能被正确渲染、正常行动
                PawnComponentsUtility.AddAndRemoveDynamicComponents(pawn, true);
                IntVec3 spot = CellFinder.RandomClosewalkCellNear(entryCell, map, 8, null);
                GenSpawn.Spawn(pawn, spot, map, WipeMode.Vanish);
            }

            // 给每个访客下达前往纪念碑的指令（目标是纪念碑内部一个可走的格子，
            // 空城计模式下内部是空地，访客能正常走进来触发看破）
            IntVec3 approach = FindWalkableMonumentApproach(m, map);
            foreach (Pawn pawn in pawns)
            {
                if (pawn.Spawned && !pawn.Destroyed)
                {
                    pawn.jobs.ClearQueuedJobs();
                    Job gotoJob = JobMaker.MakeJob(JobDefOf.Goto, approach);
                    pawn.jobs.TryTakeOrderedJob(gotoJob, JobTag.Misc);
                }
            }

            // 记录状态（questPoints 用于按任务点数动态计算行贿金额）
            float qPoints = q?.points ?? 0f;
            if (qPoints <= 0f)
            {
                qPoints = StorytellerUtility.DefaultThreatPointsNow(map);
            }

            VisitorGroupState groupState = new VisitorGroupState
            {
                monumentId = m.thingIDNumber,
                pawnIds = pawns.Select(p => p.thingIDNumber).ToList(),
                factionDefName = faction.def.defName,
                isHostileFaction = isHostile,
                arrivalTick = Find.TickManager.TicksGame,
                discovered = false,
                questPoints = qPoints
            };
            visitorGroups.Add(groupState);

            // 发送通知：把镜头直接指向第一个访客（找不到就用入口格），
            // 让玩家能立刻看到访客出现，而不是指向空荡荡的纪念碑却找不到人。
            Pawn lookPawn = pawns.FirstOrDefault(p => p.Spawned && !p.Destroyed);
            LookTargets look = lookPawn != null
                ? (LookTargets)lookPawn
                : (LookTargets)new TargetInfo(entryCell, map);
            string label = isHostile ? "KCJK_Visitors_Hostile_Label".Translate() : "KCJK_Visitors_Friendly_Label".Translate();
            string text = isHostile
                ? "KCJK_Visitors_Hostile_Text".Translate(faction.Name, pawns.Count)
                : "KCJK_Visitors_Friendly_Text".Translate(faction.Name, pawns.Count);
            Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.NeutralEvent, look);
        }

        /// <summary>
        /// 找出纪念碑内部一个能实际走到的格子，作为访客的移动目标。
        /// 空城计模式下内部为空，访客需要站进来触发看破，所以目标必须是内部可达格，
        /// 而不是纪念碑的角点（那可能是一堵墙/蓝图，导致寻路失败、访客原地呆住）。
        /// </summary>
        private IntVec3 FindWalkableMonumentApproach(MonumentMarker m, Map map)
        {
            if (m == null || map == null) return IntVec3.Invalid;

            if (m.sketch != null && m.sketch.OccupiedRect.Width > 2 && m.sketch.OccupiedRect.Height > 2)
            {
                CellRect interior = m.sketch.OccupiedRect.MovedBy(m.Position);
                interior = new CellRect(
                    interior.minX + 1, interior.minZ + 1,
                    interior.Width - 2, interior.Height - 2);
                for (int i = 0; i < 40; i++)
                {
                    IntVec3 c = interior.RandomCell;
                    if (c.InBounds(map) && c.Walkable(map)) return c;
                }
            }

            IntVec3 fallback = CellFinder.RandomClosewalkCellNear(m.Position, map, 4, null);
            return fallback.IsValid ? fallback : m.Position;
        }

        /// <summary>生成访客列表。</summary>
        private List<Pawn> GenerateVisitors(Faction faction, MonumentMarker m, bool isHostile)
        {
            Map map = m.Map;
            if (map == null) return null;

            int count;
            if (isHostile)
            {
                // 验收团：相当于当前袭击点数的人数
                float raidPoints = StorytellerUtility.DefaultThreatPointsNow(map);
                count = Mathf.Max(1, Mathf.RoundToInt(raidPoints / 100f));
                count = Mathf.Min(count, 50); // 上限 50 人防止爆卡
            }
            else
            {
                // 友好派系：5 人
                count = 5;
            }

            // 候选分组（按偏好顺序）：
            //   · 友好访客：先是商人/访客分组，退而求其次用和平、战斗分组；
            //   · 验收团（敌对）：本身就是武装验收，直接优先战斗分组。
            List<PawnGroupKindDef> candidateKinds = new List<PawnGroupKindDef>();
            if (isHostile)
            {
                candidateKinds.Add(PawnGroupKindDefOf.Combat);
            }
            else
            {
                candidateKinds.Add(PawnGroupKindDefOf.Trader);
                candidateKinds.Add(PawnGroupKindDefOf.Peaceful);
            }
            candidateKinds.Add(PawnGroupKindDefOf.Combat); // 兜底：几乎所有派系都有战斗分组

            // 依次试探候选分组，找到第一个在该点数下可用（CanGenerateFrom）的分组来生成访客。
            // 若全部不可用才真正放弃——这样既不会吃到原版 "has no usable PawnGroupMakers" 红字，
            // 也不会因为某种分组缺失就让任务静默失败。
            foreach (PawnGroupKindDef kind in candidateKinds)
            {
                if (kind == null) continue;

                PawnGroupMakerParms parms = new PawnGroupMakerParms
                {
                    faction = faction,
                    points = count * 100f,
                    groupKind = kind,
                    tile = map.Tile,
                    inhabitants = false,
                    generateFightersOnly = false
                };

                // 前置校验：该派系在此分组/点数下是否有可用分组，没有就试试下一个候选分组。
                if (!PawnGroupMakerUtility.TryGetRandomPawnGroupMaker(parms, out PawnGroupMaker _))
                {
                    continue;
                }

                IEnumerable<Pawn> pawns = PawnGroupMakerUtility.GeneratePawns(parms);
                if (pawns == null) continue;
                return pawns.ToList();
            }

            // 所有候选分组都不可用（例如点数低于该派系任何分组的生成下限），无法生成访客。
            return null;
        }

        // ---------- 每日 Tick：检查访客位置和发现 ----------

        public override void GameComponentTick()
        {
            if (Find.TickManager == null) return;

            // 每 250 ticks（约 1 游戏分钟）检查一次
            if (Find.TickManager.TicksGame % 250 != 0) return;

            try
            {
                TickVisitors();
            }
            catch (System.Exception ex)
            {
                Log.WarningOnce("[Kanjian] tick error: " + ex, 920001);
            }
        }

        /// <summary>
        /// 每轮只扫一次地图，把当前地图的 Pawn / MonumentMarker 放进字典。
        /// 原实现每个访客都做一次 AllPawnsSpawned 全扫、每组都做一次 AllThings 全扫，
        /// 250 tick 轮询时开销随地图物体数增长；改成 O(Pawn + Marker) 后轮询本身就很便宜。
        /// </summary>
        private void BuildLookups(Map map)
        {
            pawnLookup.Clear();
            IReadOnlyList<Pawn> allPawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < allPawns.Count; i++)
            {
                Pawn p = allPawns[i];
                if (p != null)
                {
                    pawnLookup[p.thingIDNumber] = p;
                }
            }

            markerLookup.Clear();
            List<Thing> markers = map.listerThings.ThingsOfDef(ThingDefOf.MonumentMarker);
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i] is MonumentMarker m)
                {
                    markerLookup[m.thingIDNumber] = m;
                }
            }
        }

        private void TickVisitors()
        {
            if (visitorGroups == null || visitorGroups.Count == 0) return;

            Map map = Find.CurrentMap;
            if (map == null) return;

            BuildLookups(map);
            var originalComp = Current.Game.GetComponent<GameComponent_KongChengJi>();

            for (int i = visitorGroups.Count - 1; i >= 0; i--)
            {
                VisitorGroupState gs = visitorGroups[i];
                if (gs.bribedOrPerformed)
                {
                    // 已处理，清理
                    visitorGroups.RemoveAt(i);
                    continue;
                }

                // 获取访客实体
                List<Pawn> pawns = new List<Pawn>();
                for (int j = gs.pawnIds.Count - 1; j >= 0; j--)
                {
                    pawnLookup.TryGetValue(gs.pawnIds[j], out Pawn pawn);
                    if (pawn == null || pawn.Destroyed || !pawn.Spawned)
                    {
                        gs.pawnIds.RemoveAt(j);
                        continue;
                    }
                    pawns.Add(pawn);
                }
                if (pawns.Count == 0)
                {
                    visitorGroups.RemoveAt(i);
                    continue;
                }

                // 获取纪念碑
                markerLookup.TryGetValue(gs.monumentId, out MonumentMarker marker);
                if (marker == null)
                {
                    // 纪念碑没了，清理
                    visitorGroups.RemoveAt(i);
                    continue;
                }

                // 行贿进行中：若行贿者已死亡/倒下/离开，或已不在执行行贿任务，
                // 则解除指派（银币已在派出时扣除，不退回），允许玩家重新指派。
                if (gs.briberPawnId >= 0)
                {
                    bool valid = false;
                    pawnLookup.TryGetValue(gs.briberPawnId, out Pawn briber);
                    if (briber != null && !briber.Destroyed && briber.Spawned && !briber.Downed
                        && briber.jobs?.curJob?.def != null
                        && briber.jobs.curJob.def.defName == "KCJK_Bribe")
                    {
                        valid = true;
                    }
                    if (!valid)
                    {
                        gs.briberPawnId = -1;
                    }
                }

                // 尚未被发现：每隔一段时间把还在外面晃荡的访客重新导向纪念碑，
                // 避免他们因为游离在小队之外、没人管而四处乱逛，迟迟走不进来看破
                if (Find.TickManager.TicksGame % 1000 == 0)
                {
                    IntVec3 approach = FindWalkableMonumentApproach(marker, map);
                    if (approach.IsValid)
                    {
                        foreach (Pawn pawn in pawns)
                        {
                            if (pawn.Spawned && !pawn.Destroyed && pawn.jobs != null
                                && (pawn.jobs.curJob == null || pawn.jobs.curJob.def != JobDefOf.Goto))
                            {
                                Job gotoJob = JobMaker.MakeJob(JobDefOf.Goto, approach);
                                pawn.jobs.TryTakeOrderedJob(gotoJob, JobTag.Misc);
                            }
                        }
                    }
                }

                if (gs.discovered)
                {
                    // 已发现：检查是否所有访客已离开地图
                    bool allGone = pawns.All(p => !p.Spawned || p.Destroyed || p.Map != map);
                    if (allGone)
                    {
                        visitorGroups.RemoveAt(i);
                    }
                    continue;
                }

                // 检查是否已有访客进入纪念碑内部
                if (marker.sketch == null) continue;
                CellRect interiorRect = GetCachedInteriorRect(gs, marker);
                if (interiorRect.Width <= 0 || interiorRect.Height <= 0) continue;

                foreach (Pawn pawn in pawns)
                {
                    if (pawn.Spawned && interiorRect.Contains(pawn.Position))
                    {
                        // 发现！
                        TriggerDiscovery(gs, marker, pawns, originalComp);
                        break;
                    }
                }
            }
        }

        /// <summary>缓存纪念碑内部矩形：只有草图或位置变化时才重算，避免每 250 tick 重新取包围盒。</summary>
        private static CellRect GetCachedInteriorRect(VisitorGroupState gs, MonumentMarker marker)
        {
            if (gs.cachedSketch != marker.sketch || gs.cachedMarkerPos != marker.Position)
            {
                CellRect monumentRect = marker.sketch.OccupiedRect.MovedBy(marker.Position);
                gs.cachedInteriorRect = new CellRect(
                    monumentRect.minX + 1, monumentRect.minZ + 1,
                    monumentRect.Width - 2, monumentRect.Height - 2);
                gs.cachedSketch = marker.sketch;
                gs.cachedMarkerPos = marker.Position;
            }
            return gs.cachedInteriorRect;
        }

        /// <summary>触发发现：根据派系关系执行不同逻辑。</summary>
        private void TriggerDiscovery(VisitorGroupState gs, MonumentMarker marker,
            List<Pawn> pawns, GameComponent_KongChengJi originalComp)
        {
            gs.discovered = true;

            // 获取派系
            Faction faction = Find.FactionManager.AllFactionsListForReading
                .FirstOrDefault(f => f.def.defName == gs.factionDefName);
            if (faction == null) return;

            // 触发原版空城计败露逻辑
            var markerState = originalComp?.states?.FirstOrDefault(s => s.id == gs.monumentId);
            if (markerState != null)
            {
                markerState.discovered = true;
            }

            // 发送败露消息
            string msg = gs.isHostileFaction
                ? "KCJK_Discovered_Hostile".Translate(faction.Name)
                : "KCJK_Discovered_Friendly".Translate(faction.Name);
            Messages.Message(msg, marker, MessageTypeDefOf.ThreatBig);

            if (gs.isHostileFaction)
            {
                // 验收团：发现 → 转变为袭击
                // 让访客变为敌对
                foreach (Pawn pawn in pawns)
                {
                    if (pawn.Spawned && !pawn.Destroyed)
                    {
                        pawn.mindState.mentalStateHandler.TryStartMentalState(
                            MentalStateDefOf.Manhunter, null, true, false);
                    }
                }
                Messages.Message("KCJK_Attack_Now".Translate(faction.Name), marker, MessageTypeDefOf.ThreatBig);
            }
            else
            {
                // 友好派系：发现 → 撤离
                foreach (Pawn pawn in pawns)
                {
                    if (pawn.Spawned && !pawn.Destroyed)
                    {
                        pawn.jobs.ClearQueuedJobs();
                        pawn.jobs.TryTakeOrderedJob(new Job(JobDefOf.Flee, pawn.Position));
                    }
                }
                Messages.Message("KCJK_Retreat".Translate(faction.Name), marker, MessageTypeDefOf.NegativeEvent);
            }

            // 触发原版空城计的败露事件（延迟袭击等）
            // 我们通过设置 markerState.discovered = true 让原版在下次 TickCore 中处理
            // 但原版 TryDiscover 已被我们拦截，所以直接从原版组件触发 FailKongChengJi
            TriggerOriginalFail(marker, markerState, originalComp);
        }

        /// <summary>通过反射调用原版 FailKongChengJi 方法。</summary>
        private void TriggerOriginalFail(MonumentMarker marker, MarkerState markerState,
            GameComponent_KongChengJi originalComp)
        {
            if (originalComp == null || markerState == null) return;

            // 查找关联的任务
            Quest quest = FindQuestForMarker(marker);
            if (quest == null) return;

            // 直接调用原版 FailKongChengJi（通过反射）
            var method = AccessTools.Method(
                typeof(GameComponent_KongChengJi),
                "FailKongChengJi",
                new Type[] { typeof(MarkerState), typeof(MonumentMarker), typeof(Quest) }
            );
            if (method != null)
            {
                method.Invoke(originalComp, new object[] { markerState, marker, quest });
            }
        }

        // ---------- 行贿/歌舞成功处理 ----------

        /// <summary>执行行贿或歌舞成功后的逻辑。</summary>
        public void OnBribeOrPerformanceSuccess(MonumentMarker marker, VisitorGroupState gs)
        {
            gs.bribedOrPerformed = true;

            Map map = Find.CurrentMap;
            if (map == null) return;

            // 获取访客并让他们离开
            List<Pawn> pawns = map.mapPawns.AllPawnsSpawned
                .Where(p => gs.pawnIds.Contains(p.thingIDNumber) && p.Spawned && !p.Destroyed)
                .ToList();

            foreach (Pawn pawn in pawns)
            {
                // 停止狂暴状态
                if (pawn.mindState.mentalStateHandler.CurStateDef == MentalStateDefOf.Manhunter)
                {
                    pawn.mindState.mentalStateHandler.Reset();
                }
                // 让他们离开地图
                pawn.jobs.ClearQueuedJobs();
                Job fleeJob = JobMaker.MakeJob(JobDefOf.Goto, CellFinder.RandomEdgeCell(map));
                pawn.jobs.TryTakeOrderedJob(fleeJob, JobTag.Misc);
            }

            // 恢复原版空城计状态：重置 discovered 和移除 ExposureEvent
            var originalComp = Current.Game.GetComponent<GameComponent_KongChengJi>();
            if (originalComp != null)
            {
                // 重置 markerState.discovered
                var markerState = originalComp.states?.FirstOrDefault(s => s.id == gs.monumentId);
                if (markerState != null)
                {
                    markerState.discovered = false;
                    markerState.lastRollTick = Find.TickManager.TicksGame;
                }

                // 移除 ExposureEvent（防止延迟袭击触发）
                if (originalComp.exposures != null && marker != null)
                {
                    if (marker.questTags != null && marker.questTags.Count > 0)
                    {
                        string tag = marker.questTags[0];
                        originalComp.exposures.RemoveAll(e => e.questTag == tag && !e.blameShifted);
                    }
                }
            }

            Messages.Message("KCJK_Salvage_Success".Translate(), marker, MessageTypeDefOf.PositiveEvent);
        }

        // ---------- 工具方法 ----------

        public VisitorGroupState GetVisitorGroup(MonumentMarker marker)
        {
            if (marker == null) return null;
            return visitorGroups?.FirstOrDefault(g => g.monumentId == marker.thingIDNumber && !g.bribedOrPerformed);
        }

        /// <summary>按访客实体反查其所属的活跃访客组（未处理、未离开）。</summary>
        public VisitorGroupState GetVisitorGroupForPawn(Pawn pawn)
        {
            if (pawn == null || visitorGroups == null) return null;
            return visitorGroups.FirstOrDefault(g =>
                !g.bribedOrPerformed && g.pawnIds.Contains(pawn.thingIDNumber));
        }

        /// <summary>某访客实体当前是否为可交互（可行贿/歌舞）的活跃访客。</summary>
        public bool IsActiveVisitorPawn(Pawn pawn)
        {
            return GetVisitorGroupForPawn(pawn) != null;
        }

        /// <summary>按访客组反查关联的纪念碑。</summary>
        public MonumentMarker GetMarkerForGroup(VisitorGroupState gs)
        {
            if (gs == null) return null;
            Map map = Find.CurrentMap;
            if (map == null) return null;
            List<Thing> markers = map.listerThings.ThingsOfDef(ThingDefOf.MonumentMarker);
            for (int i = 0; i < markers.Count; i++)
            {
                if (markers[i] is MonumentMarker m && m.thingIDNumber == gs.monumentId)
                {
                    return m;
                }
            }
            return null;
        }

        private Faction GetQuestFaction(Quest q)
        {
            if (q == null) return null;
            IEnumerable<Faction> factions = q.InvolvedFactions;
            if (factions == null) return null;
            foreach (Faction f in factions)
            {
                if (f != null && f != Faction.OfPlayer && !f.temporary && !f.def.permanentEnemy)
                    return f;
            }
            return null;
        }

        private Quest FindQuestForMarker(MonumentMarker marker)
        {
            if (marker == null || Find.QuestManager == null) return null;
            foreach (Quest q in Find.QuestManager.QuestsListForReading)
            {
                if (q == null || q.State != QuestState.Ongoing) continue;
                foreach (GlobalTargetInfo t in q.QuestLookTargets)
                {
                    if (t.Thing is MonumentMarker mm && mm.thingIDNumber == marker.thingIDNumber)
                        return q;
                }
            }
            return null;
        }
    }

    // ======================================================================
    // Mod 设置
    // ======================================================================
    public class KanjianMod : Mod
    {
        public static KanjianSettings settings;

        public KanjianMod(ModContentPack content) : base(content)
        {
            settings = GetSettings<KanjianSettings>();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard ls = new Listing_Standard();
            ls.Begin(inRect);

            settings.sizeThreshold = (int)ls.SliderLabeled(
                "KCJK_Settings_SizeThreshold".Translate(settings.sizeThreshold),
                settings.sizeThreshold, 0, 100,
                tooltip: "KCJK_Settings_SizeThreshold_Tooltip".Translate());

            ls.Gap(8f);
            settings.visitorChancePercent = ls.SliderLabeled(
                "KCJK_Settings_VisitorChance".Translate(settings.visitorChancePercent.ToString("0.##")),
                settings.visitorChancePercent, 0f, 100f,
                tooltip: "KCJK_Settings_VisitorChance_Tooltip".Translate());

            ls.Gap(8f);
            settings.lowGoodwillThreshold = (int)ls.SliderLabeled(
                "KCJK_Settings_LowGoodwill".Translate(settings.lowGoodwillThreshold),
                settings.lowGoodwillThreshold, -100, 100,
                tooltip: "KCJK_Settings_LowGoodwill_Tooltip".Translate());

            ls.Gap(8f);
            settings.bribePointFactor = ls.SliderLabeled(
                "KCJK_Settings_BribeFactor".Translate(settings.bribePointFactor.ToString("0.##")),
                settings.bribePointFactor, 0f, 5f,
                tooltip: "KCJK_Settings_BribeFactor_Tooltip".Translate());

            ls.Gap(8f);
            settings.hostileBribeMult = ls.SliderLabeled(
                "KCJK_Settings_HostileBribeMult".Translate(settings.hostileBribeMult.ToString("0.##")),
                settings.hostileBribeMult, 1f, 10f,
                tooltip: "KCJK_Settings_HostileBribeMult_Tooltip".Translate());

            ls.Gap(8f);
            settings.salvageChancePercent = ls.SliderLabeled(
                "KCJK_Settings_SuccessChance".Translate(settings.salvageChancePercent.ToString("0.##")),
                settings.salvageChancePercent, 0f, 100f,
                tooltip: "KCJK_Settings_SuccessChance_Tooltip".Translate());

            ls.Gap(8f);
            settings.socialBonusPerLevel = ls.SliderLabeled(
                "KCJK_Settings_SocialBonus".Translate(settings.socialBonusPerLevel.ToString("0.##")),
                settings.socialBonusPerLevel, 0f, 10f,
                tooltip: "KCJK_Settings_SocialBonus_Tooltip".Translate());

            ls.Gap(16f);
            ls.Label("KCJK_Settings_Note".Translate());

            ls.End();
        }

        public override string SettingsCategory() => "KCJK_Settings_Category".Translate();
    }

    // ======================================================================
    // 行贿金额：按任务点数动态计算（符合原版按点数换算逻辑）
    // 行贿银币 = max(1, 任务点数 × 点数系数 × 敌对倍率)
    // ======================================================================
    public static class BribeCost
    {
        public static int For(VisitorGroupState gs)
        {
            KanjianSettings s = KanjianMod.settings;
            float factor = s?.bribePointFactor ?? 0.5f;
            float hostileMult = s?.hostileBribeMult ?? 2f;

            float points = gs?.questPoints ?? 0f;
            if (points <= 0f && Find.CurrentMap != null)
            {
                points = StorytellerUtility.DefaultThreatPointsNow(Find.CurrentMap);
            }

            float cost = points * factor;
            if (gs != null && gs.isHostileFaction)
            {
                cost *= hostileMult;
            }

            return Mathf.Max(1, Mathf.RoundToInt(cost));
        }
    }

    // ======================================================================
    // 行贿成功率：随行贿者的社交等级浮动
    // 基准 = salvageChancePercent（默认 50%）对应社交 5，每高于/低于 5 点
    // 按 socialBonusPerLevel（默认 4%）调整。最终成功率限制在 10%~100% 。
    // ======================================================================
    public static class BribeChance
    {
        public const float ReferenceSocial = 5f;
        public const float MinChance = 10f;
        public const float MaxChance = 100f;

        /// <summary>按行贿者的社交等级返回行贿成功率。</summary>
        public static float ForLevel(int socialLevel)
        {
            KanjianSettings s = KanjianMod.settings;
            float baseChance = s?.salvageChancePercent ?? 50f;
            float perLevel = s?.socialBonusPerLevel ?? 4f;
            float adjusted = baseChance + (socialLevel - ReferenceSocial) * perLevel;
            return Mathf.Clamp(adjusted, MinChance, MaxChance);
        }
    }

    // ======================================================================
    // 银币工具：行贿的检查/扣除改用「全殖民地已生成的银币」，
    // 而不是原版 TradeUtility 的 ColonyHasEnoughSilver / LaunchSilver。
    // 原版那套只统计「处于已供电的轨道贸易信标范围内」的银币（可贸易/发射物），
    // 存放在普通仓库、货架、地板上（没有信标）的银币不会被算进去，
    // 导致明明有很多银却提示"银币不足，无法行贿"。
    // ======================================================================
    public static class KanjianSilver
    {
        /// <summary>全殖民地现存银币总数（所有殖民地地图上已生成的银币，含仓储/货架/地板）。</summary>
        public static int ColonyTotalSilver()
        {
            int total = 0;
            if (Find.Maps == null) return 0;
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map map = Find.Maps[i];
                if (map == null) continue;
                List<Thing> silverList = map.listerThings.ThingsOfDef(ThingDefOf.Silver);
                for (int j = 0; j < silverList.Count; j++)
                {
                    Thing t = silverList[j];
                    if (t != null && t.Spawned && !t.Destroyed)
                        total += t.stackCount;
                }
            }
            return total;
        }

        /// <summary>从现存银币中扣除 amount。优先扣当前地图，不够再从其它地图扣。</summary>
        public static void SpendSilver(Map preferMap, int amount)
        {
            int remaining = amount;
            remaining = TakeFromMap(preferMap, remaining);
            if (remaining <= 0 || Find.Maps == null) return;
            for (int i = 0; i < Find.Maps.Count && remaining > 0; i++)
            {
                Map map = Find.Maps[i];
                if (map == null || map == preferMap) continue;
                remaining = TakeFromMap(map, remaining);
            }
        }

        private static int TakeFromMap(Map map, int amount)
        {
            int remaining = amount;
            if (map == null) return remaining;
            List<Thing> silverList = map.listerThings.ThingsOfDef(ThingDefOf.Silver);
            for (int i = silverList.Count - 1; i >= 0 && remaining > 0; i--)
            {
                Thing t = silverList[i];
                if (t == null || !t.Spawned || t.Destroyed || t.stackCount <= 0) continue;
                int take = Mathf.Min(remaining, t.stackCount);
                t.SplitOff(take).Destroy(DestroyMode.Vanish);
                remaining -= take;
            }
            return remaining;
        }
    }

    public class KanjianSettings : ModSettings
    {
        public int sizeThreshold = 13;              // 纪念碑大小阈值（超过此值触发访客机制）
        public float visitorChancePercent = 5f;     // 访客每日到达概率（%）
        public int lowGoodwillThreshold = 30;       // 低好感阈值（<此值 = 验收团）
        public float bribePointFactor = 0.5f;       // 行贿金额 = 任务点数 × 此系数
        public float hostileBribeMult = 2f;         // 验收团（敌对派系）行贿金额倍率
        public float salvageChancePercent = 50f;    // 行贿/歌舞成功率（%）
        public float socialBonusPerLevel = 4f;       // 行贿：社交每高于/低于 5 点调整的成功率百分点（% / 级）

        public override void ExposeData()
        {
            Scribe_Values.Look(ref sizeThreshold, "sizeThreshold", 13);
            Scribe_Values.Look(ref visitorChancePercent, "visitorChancePercent", 5f);
            Scribe_Values.Look(ref lowGoodwillThreshold, "lowGoodwillThreshold", 30);
            Scribe_Values.Look(ref bribePointFactor, "bribePointFactor", 0.5f);
            Scribe_Values.Look(ref hostileBribeMult, "hostileBribeMult", 2f);
            Scribe_Values.Look(ref salvageChancePercent, "salvageChancePercent", 50f);
            Scribe_Values.Look(ref socialBonusPerLevel, "socialBonusPerLevel", 4f);
        }
    }

    // ======================================================================
    // 行贿确认对话框
    // ======================================================================
    public class Dialog_Bribe : Window
    {
        private readonly MonumentMarker marker;
        private readonly VisitorGroupState group;
        private readonly List<Pawn> candidates;
        private Pawn selectedBriber;
        private Vector2 scroll;

        public override Vector2 InitialSize => new Vector2(520f, 460f);

        public Dialog_Bribe(MonumentMarker m, VisitorGroupState g)
        {
            marker = m;
            group = g;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnCancel = true;

            // 收集可派遣的行贿者：当前地图上可行动的殖民者（未倒下/未发狂/清醒/人形）
            candidates = new List<Pawn>();
            Map map = Find.CurrentMap;
            if (map != null && map.mapPawns != null)
            {
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    if (p == null || p.Destroyed || !p.Spawned || !p.RaceProps.Humanlike) continue;
                    if (p.Downed || !p.Awake() || p.IsBurning()) continue;
                    if (group != null && p.thingIDNumber == group.briberPawnId) continue; // 已派此人
                    candidates.Add(p);
                }
            }
            // 按社交等级从高到低排列（社交越高越容易成功）
            candidates = candidates
                .OrderByDescending(p => p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0)
                .ThenBy(p => p.LabelShort)
                .ToList();
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 28f), "KCJK_Bribe_Title".Translate());
            Text.Font = GameFont.Small;

            float y = inRect.y + 32f;
            int cost = BribeCost.For(group);
            int totalSilver = KanjianSilver.ColonyTotalSilver();
            bool canAfford = totalSilver >= cost;

            // 说明
            string info = "KCJK_Bribe_Text".Translate(cost);
            float infoH = Text.CalcHeight(info, inRect.width - 20f);
            Widgets.Label(new Rect(inRect.x + 4f, y, inRect.width - 20f, infoH), info);
            y += infoH + 4f;

            // 银币余额
            if (!canAfford) GUI.color = Color.red;
            Widgets.Label(new Rect(inRect.x + 4f, y, inRect.width - 20f, 22f),
                "KCJK_Bribe_Balance".Translate(cost, totalSilver));
            if (!canAfford) GUI.color = Color.white;
            y += 26f;

            // 选择行贿者
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 22f), "KCJK_Bribe_SelectPawn".Translate());
            y += 24f;

            if (candidates.Count == 0)
            {
                Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), "KCJK_Bribe_NoBriber".Translate());
            }
            else
            {
                const float entryH = 44f;
                const float iconSize = 32f;
                float listH = inRect.yMax - 46f - y;
                if (listH < 60f) listH = 60f;
                float totalH = candidates.Count * entryH;

                Rect outRect = new Rect(inRect.x, y, inRect.width, listH);
                Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, totalH);
                Widgets.BeginScrollView(outRect, ref scroll, viewRect);

                for (int i = 0; i < candidates.Count; i++)
                {
                    Pawn p = candidates[i];
                    Rect r = new Rect(0f, i * entryH, viewRect.width, entryH - 2f);
                    bool sel = p == selectedBriber;
                    Widgets.DrawHighlightIfMouseover(r);
                    if (sel) Widgets.DrawBox(r, 2);

                    Widgets.ThingIcon(new Rect(4f, i * entryH + 6f, iconSize, iconSize), p);

                    int social = p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
                    float chance = BribeChance.ForLevel(social);
                    string line = "KCJK_Bribe_Row".Translate(p.NameShortColored, social, chance.ToString("0.##"));
                    Widgets.Label(new Rect(iconSize + 10f, i * entryH + 6f, viewRect.width - iconSize - 16f, entryH - 8f), line);

                    if (Widgets.ButtonInvisible(r))
                    {
                        selectedBriber = p;
                    }
                }
                Widgets.EndScrollView();
            }

            // 底部按钮
            float bY = inRect.yMax - 42f;
            bool canDispatch = selectedBriber != null;
            if (canAfford && canDispatch
                && Widgets.ButtonText(new Rect(inRect.x, bY, 150f, 34f), "KCJK_Bribe_Confirm".Translate()))
            {
                DispatchBribe();
                Close();
            }

            if (!canAfford || !canDispatch)
            {
                string reason;
                if (!canAfford) reason = "KCJK_Bribe_NoSilver".Translate();
                else if (candidates.Count == 0) reason = "KCJK_Bribe_NoBriber".Translate();
                else reason = "KCJK_Bribe_SelectHint".Translate();
                GUI.color = new Color(0.55f, 0.65f, 0.75f, 1f);
                Widgets.Label(new Rect(inRect.x, bY, 150f, 34f), reason);
                GUI.color = Color.white;
            }

            if (Widgets.ButtonText(new Rect(inRect.xMax - 140f, bY, 140f, 34f), "KCJK_Bribe_Cancel".Translate()))
            {
                Close();
            }
        }

        /// <summary>扣减银币并派遣选中的殖民者前往行贿，结算在行贿者抵达后进行。</summary>
        private void DispatchBribe()
        {
            if (selectedBriber == null) return;

            // 扣钱（全殖民地银币，不限于贸易信标范围）
            int cost = BribeCost.For(group);
            KanjianSilver.SpendSilver(Find.CurrentMap, cost);

            // 找到当前存活的第一个访客作为行贿对象
            Pawn target = FindFirstVisitor();
            if (target == null)
            {
                Messages.Message("KCJK_Bribe_NoTarget".Translate(), marker, MessageTypeDefOf.RejectInput);
                return;
            }

            // 记录进行中的行贿，并下令行贿者前往
            group.briberPawnId = selectedBriber.thingIDNumber;
            JobDef jobDef = DefDatabase<JobDef>.GetNamed("KCJK_Bribe");
            Job job = JobMaker.MakeJob(jobDef, target);
            selectedBriber.jobs.ClearQueuedJobs();
            selectedBriber.jobs.TryTakeOrderedJob(job, JobTag.Misc);

            Messages.Message("KCJK_Bribe_Dispatched".Translate(selectedBriber.NameShortColored),
                marker, MessageTypeDefOf.NeutralEvent);
        }

        /// <summary>返回访客组中当前存活的第一个访客。</summary>
        private Pawn FindFirstVisitor()
        {
            Map map = Find.CurrentMap;
            if (map == null || group == null || group.pawnIds == null) return null;
            foreach (int id in group.pawnIds)
            {
                Pawn p = map.mapPawns.AllPawnsSpawned.FirstOrDefault(x => x.thingIDNumber == id);
                if (p != null && !p.Destroyed && p.Spawned) return p;
            }
            return null;
        }
    }

    // ======================================================================
    // 歌舞表演确认对话框
    // ======================================================================
    public class Dialog_Performance : Window
    {
        private readonly MonumentMarker marker;
        private readonly VisitorGroupState group;

        public override Vector2 InitialSize => new Vector2(400f, 200f);

        public Dialog_Performance(MonumentMarker m, VisitorGroupState g)
        {
            marker = m;
            group = g;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
            closeOnCancel = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 30f), "KCJK_Performance_Title".Translate());
            Text.Font = GameFont.Small;

            float chance = KanjianMod.settings?.salvageChancePercent ?? 50f;

            float y = inRect.y + 40f;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 60f),
                "KCJK_Performance_Text".Translate(chance.ToString("0.##")));

            float bY = inRect.yMax - 40f;
            if (Widgets.ButtonText(new Rect(inRect.x, bY, 140f, 34f), "KCJK_Performance_Confirm".Translate()))
            {
                // 掷骰
                if (Rand.Chance(chance / 100f))
                {
                    var comp = Current.Game.GetComponent<GameComponent_Kanjian>();
                    comp?.OnBribeOrPerformanceSuccess(marker, group);
                    Messages.Message("KCJK_Performance_Success".Translate(), marker, MessageTypeDefOf.PositiveEvent);
                }
                else
                {
                    Messages.Message("KCJK_Performance_Fail".Translate(), marker, MessageTypeDefOf.NegativeEvent);
                }
                Close();
            }

            if (Widgets.ButtonText(new Rect(inRect.xMax - 140f, bY, 140f, 34f), "KCJK_Performance_Cancel".Translate()))
            {
                Close();
            }
        }
    }

    // ======================================================================
    // 行贿任务驱动：让被指派的殖民者走到访客面前完成行贿结算。
    // 成功率由行贿者的社交等级决定（见 BribeChance），与面板点击脱钩——
    // 只有真正派人前往，才能接触访客行贿。
    // 由 Defs/Jobs.xml 的 KCJK_Bribe JobDef（driverClass）引用。
    // ======================================================================
    public class JobDriver_Bribe : JobDriver
    {
        private const TargetIndex VisitorInd = TargetIndex.A;

        private Pawn Visitor => (Pawn)(job?.GetTarget(VisitorInd).Thing);

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // 行贿对象是别派系的访客，无需也无法占用其预约位；直接放行。
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(VisitorInd);

            // 走到访客面前
            yield return Toils_Goto.GotoThing(VisitorInd, PathEndMode.Touch, false)
                .FailOn(() => Visitor == null || Visitor.Destroyed);

            // 靠近后短暂停顿，假装交涉
            yield return Toils_General.Wait(60, VisitorInd);

            // 结算行贿结果
            yield return Toils_General.Do(ApplyBribeResult);
        }

        /// <summary>抵达后进行行贿结算（成功/失败均不再依赖面板点击）。</summary>
        private void ApplyBribeResult()
        {
            var comp = Current.Game?.GetComponent<GameComponent_Kanjian>();
            if (comp == null) return;

            Pawn visitor = Visitor;
            if (visitor == null) return;

            VisitorGroupState gs = comp.GetVisitorGroupForPawn(visitor);
            if (gs == null || gs.bribedOrPerformed || gs.discovered)
            {
                // 已被处理或已败露，本次行贿作废
                return;
            }

            MonumentMarker marker = comp.GetMarkerForGroup(gs);
            if (marker == null) return;

            // 依据行贿者社交等级计算成功率
            int social = pawn.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
            float chance = BribeChance.ForLevel(social);

            if (Rand.Chance(chance / 100f))
            {
                comp.OnBribeOrPerformanceSuccess(marker, gs);
                Messages.Message("KCJK_Bribe_Success".Translate(), marker, MessageTypeDefOf.PositiveEvent);
            }
            else
            {
                // 失败：解除指派，允许玩家换人再次派人行贿
                gs.briberPawnId = -1;
                Messages.Message("KCJK_Bribe_Fail".Translate(), marker, MessageTypeDefOf.NegativeEvent);
            }
        }
    }
}
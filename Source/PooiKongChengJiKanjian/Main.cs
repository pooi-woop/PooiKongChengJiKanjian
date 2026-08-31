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
    // Harmony 补丁：拦截原版 TryDiscover，判定纪念碑大小决定是否用访客机制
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

            // 检查纪念碑大小
            if (m?.sketch == null) return true;
            CellRect rect = m.sketch.OccupiedRect;
            int threshold = settings.sizeThreshold;
            bool isLarge = rect.Width > threshold || rect.Height > threshold;
            if (!isLarge) return true; // 不够大，用原版虚空看破

            // 触发访客机制
            kanjian.TrySpawnVisitors(s, m, q);
            return false; // 跳过原版 TryDiscover
        }
    }

    // ======================================================================
    // Harmony 补丁：在纪念碑 Gizmo 上添加行贿/歌舞按钮（有访客且败露时）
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
            if (kanjian == null) yield break;
            if (__instance == null) yield break;

            // 检查是否有活跃的访客组关联此纪念碑，且已败露
            var group = kanjian.GetVisitorGroup(__instance);
            if (group == null || !group.discovered) yield break;

            // 行贿按钮
            yield return new Command_Action
            {
                icon = KanjianAssets.iconBribe,
                defaultLabel = "KCJK_Bribe_Label".Translate(),
                defaultDesc = "KCJK_Bribe_Desc".Translate(KanjianMod.settings?.bribeSilver ?? 500),
                action = () =>
                {
                    Find.WindowStack.Add(new Dialog_Bribe(__instance, group));
                }
            };

            // 歌舞表演按钮
            yield return new Command_Action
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
                    Find.WindowStack.Add(new Dialog_Performance(__instance, group));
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
        }
    }

    // ======================================================================
    // GameComponent：主逻辑
    // ======================================================================
    public class GameComponent_Kanjian : GameComponent
    {
        public List<VisitorGroupState> visitorGroups = new List<VisitorGroupState>();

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

            // 在边缘生成
            IntVec3 spawnSpot = CellFinder.RandomEdgeCell(map);
            foreach (Pawn pawn in pawns)
            {
                IntVec3 spot = CellFinder.RandomClosewalkCellNear(spawnSpot, map, 8, null);
                GenSpawn.Spawn(pawn, spot, map, WipeMode.Vanish);
            }

            // 给每个访客下达前往纪念碑的指令
            IntVec3 monumentCenter = m.Position;
            foreach (Pawn pawn in pawns)
            {
                Job gotoJob = JobMaker.MakeJob(JobDefOf.Goto, monumentCenter);
                pawn.jobs.TryTakeOrderedJob(gotoJob, JobTag.Misc);
            }

            // 记录状态
            VisitorGroupState groupState = new VisitorGroupState
            {
                monumentId = m.thingIDNumber,
                pawnIds = pawns.Select(p => p.thingIDNumber).ToList(),
                factionDefName = faction.def.defName,
                isHostileFaction = isHostile,
                arrivalTick = Find.TickManager.TicksGame,
                discovered = false
            };
            visitorGroups.Add(groupState);

            // 发送通知
            string label = isHostile ? "KCJK_Visitors_Hostile_Label".Translate() : "KCJK_Visitors_Friendly_Label".Translate();
            string text = isHostile
                ? "KCJK_Visitors_Hostile_Text".Translate(faction.Name, pawns.Count)
                : "KCJK_Visitors_Friendly_Text".Translate(faction.Name, pawns.Count);
            Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.NeutralEvent, m);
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

            PawnGroupMakerParms parms = new PawnGroupMakerParms
            {
                faction = faction,
                points = count * 100f,
                groupKind = PawnGroupKindDefOf.Trader,
                tile = map.Tile,
                inhabitants = false,
                generateFightersOnly = false
            };
            IEnumerable<Pawn> pawns = PawnGroupMakerUtility.GeneratePawns(parms);
            if (pawns == null) return null;
            return pawns.ToList();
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

        private void TickVisitors()
        {
            if (visitorGroups == null || visitorGroups.Count == 0) return;

            Map map = Find.CurrentMap;
            if (map == null) return;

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
                    Pawn pawn = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.thingIDNumber == gs.pawnIds[j]);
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
                MonumentMarker marker = map.listerThings.AllThings
                    .OfType<MonumentMarker>()
                    .FirstOrDefault(t => t.thingIDNumber == gs.monumentId);
                if (marker == null)
                {
                    // 纪念碑没了，清理
                    visitorGroups.RemoveAt(i);
                    continue;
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
                CellRect monumentRect = marker.sketch.OccupiedRect;
                monumentRect = monumentRect.MovedBy(marker.Position);

                // 排除外墙一圈（只检查内部）
                CellRect interiorRect = new CellRect(
                    monumentRect.minX + 1, monumentRect.minZ + 1,
                    monumentRect.Width - 2, monumentRect.Height - 2
                );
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

            ls.Label("KCJK_Settings_SizeThreshold".Translate(settings.sizeThreshold));
            settings.sizeThreshold = (int)ls.Slider(settings.sizeThreshold, 0, 100);

            ls.Gap(8f);
            ls.Label("KCJK_Settings_VisitorChance".Translate(settings.visitorChancePercent.ToString("0.##")));
            settings.visitorChancePercent = ls.Slider(settings.visitorChancePercent, 0f, 100f);

            ls.Gap(8f);
            ls.Label("KCJK_Settings_LowGoodwill".Translate(settings.lowGoodwillThreshold));
            settings.lowGoodwillThreshold = (int)ls.Slider(settings.lowGoodwillThreshold, -100, 100);

            ls.Gap(8f);
            ls.Label("KCJK_Settings_BribeSilver".Translate(settings.bribeSilver));
            settings.bribeSilver = (int)ls.Slider(settings.bribeSilver, 0, 5000);

            ls.Gap(8f);
            ls.Label("KCJK_Settings_SuccessChance".Translate(settings.salvageChancePercent.ToString("0.##")));
            settings.salvageChancePercent = ls.Slider(settings.salvageChancePercent, 0f, 100f);

            ls.Gap(16f);
            ls.Label("KCJK_Settings_Note".Translate());

            ls.End();
        }

        public override string SettingsCategory() => "KCJK_Settings_Category".Translate();
    }

    public class KanjianSettings : ModSettings
    {
        public int sizeThreshold = 13;              // 纪念碑大小阈值（超过此值触发访客机制）
        public float visitorChancePercent = 5f;     // 访客每日到达概率（%）
        public int lowGoodwillThreshold = 30;        // 低好感阈值（<此值 = 验收团）
        public int bribeSilver = 500;               // 行贿所需银币
        public float salvageChancePercent = 50f;     // 行贿/歌舞成功率（%）

        public override void ExposeData()
        {
            Scribe_Values.Look(ref sizeThreshold, "sizeThreshold", 13);
            Scribe_Values.Look(ref visitorChancePercent, "visitorChancePercent", 5f);
            Scribe_Values.Look(ref lowGoodwillThreshold, "lowGoodwillThreshold", 30);
            Scribe_Values.Look(ref bribeSilver, "bribeSilver", 500);
            Scribe_Values.Look(ref salvageChancePercent, "salvageChancePercent", 50f);
        }
    }

    // ======================================================================
    // 行贿确认对话框
    // ======================================================================
    public class Dialog_Bribe : Window
    {
        private readonly MonumentMarker marker;
        private readonly VisitorGroupState group;

        public override Vector2 InitialSize => new Vector2(400f, 200f);

        public Dialog_Bribe(MonumentMarker m, VisitorGroupState g)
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
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 30f), "KCJK_Bribe_Title".Translate());
            Text.Font = GameFont.Small;

            int cost = KanjianMod.settings?.bribeSilver ?? 500;
            float chance = KanjianMod.settings?.salvageChancePercent ?? 50f;
            bool canAfford = TradeUtility.ColonyHasEnoughSilver(Find.CurrentMap, cost);

            float y = inRect.y + 40f;
            Widgets.Label(new Rect(inRect.x, y, inRect.width, 60f),
                "KCJK_Bribe_Text".Translate(cost, chance.ToString("0.##")));

            if (!canAfford)
            {
                GUI.color = Color.red;
                Widgets.Label(new Rect(inRect.x, y + 60f, inRect.width, 24f),
                    "KCJK_Bribe_NoSilver".Translate());
                GUI.color = Color.white;
            }

            float bY = inRect.yMax - 40f;
            if (canAfford && Widgets.ButtonText(new Rect(inRect.x, bY, 140f, 34f), "KCJK_Bribe_Confirm".Translate()))
            {
                // 扣钱
                TradeUtility.LaunchSilver(Find.CurrentMap, cost);
                // 掷骰
                if (Rand.Chance(chance / 100f))
                {
                    var comp = Current.Game.GetComponent<GameComponent_Kanjian>();
                    comp?.OnBribeOrPerformanceSuccess(marker, group);
                    Messages.Message("KCJK_Bribe_Success".Translate(), marker, MessageTypeDefOf.PositiveEvent);
                }
                else
                {
                    Messages.Message("KCJK_Bribe_Fail".Translate(), marker, MessageTypeDefOf.NegativeEvent);
                }
                Close();
            }

            if (Widgets.ButtonText(new Rect(inRect.xMax - 140f, bY, 140f, 34f), "KCJK_Bribe_Cancel".Translate()))
            {
                Close();
            }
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
}
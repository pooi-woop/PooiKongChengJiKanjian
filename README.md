# 空城计:看破 (Empty Fort: Discernment)

> "虚实之间，人心难测。" —— 假的真不了，访客一来便知分晓。

## 简介

这是「空城计」的**拓展模组**，需要先安装本体。启用后，本体「保护期内每天被发现概率」被全新的**访客看破**机制取代：

委托派系不再"凭空"看穿你的空城——他们按**「访客每日到达概率」**（默认 5%，可调）派访客到你的殖民地实地验收。访客会走到纪念碑前，一旦**踏进建筑内部**，便会发现里面空无一物，空城计当场败露。

面对访客，你并非束手无策：可以**行贿**，或解锁后技**歌舞表演**，有概率让他们满意离开、瞒天过海。

## 核心机制

### 访客看破（取代本体每日发现）

- 启用后，本体「保护期内每天被发现概率」不再生效，改为每日按「访客每日到达概率」判定是否派访客。
- 访客看破对**所有采用空城计的纪念碑**生效（本体「大小阈值」滑条仅作兼容保留，不再影响触发范围）。
- 访客从地图边缘进入，走向纪念碑内部；只要有一名访客**踏进内部空地**，空城计即败露。

### 派系反应（取决于好感度）

| 派系好感度 | 派出的队伍 | 败露后 |
|-----------|------------|--------|
| 低于阈值（默认 30） | **验收团**：人数约等于当前袭击点数对应的人数（上限 50） | 立即**转为袭击**！ |
| 达到或高于阈值 | **5 名友好访客** | 失望撤离，不会攻击 |

### 挽回手段

#### 行贿

- 在纪念碑或访客身上点击「行贿」按钮（访客头顶会出现「?」标记提示可交互）。
- 花费银币 = **任务点数 × 行贿点数系数**（默认 0.5；验收团额外 ×2），并**指派一名殖民者亲自走到访客面前**完成行贿。
- 成功率以**社交 5 为基准**（= 行贿/歌舞成功率，默认 50%），每高于/低于 1 级社交 ±「社交影响」百分点（默认 4%），最终限制在 10%~100%。
- 银币从**整个殖民地**扣除（不限贸易信标范围），库房/货架/地板上的银币都可用。
- 成功后访客离开，空城计未被揭穿，**任务继续**。

#### 歌舞表演

- 后置科技：需先研究本体「空城计」，再研究「**歌舞表演**」科技（400 点）。
- 需要**谒见厅（王座）**才能真正施展（研究完成时会收到解锁提示信）。
- 在纪念碑或访客身上点击「歌舞表演」按钮，成功率 = 行贿/歌舞成功率（默认 50%）。
- 成功后访客离开，空城计未被揭穿，**任务继续**。

## 设置选项

| 设置项 | 范围 | 默认值 | 说明 |
|--------|------|--------|------|
| 纪念碑大小阈值 | 0~100 | 13 | 兼容保留项，启用看破后不再影响触发范围 |
| 访客每日到达概率 | 0%~100% | 5% | 保护期内每天判定是否派访客；0% = 永不派访客 |
| 低好感阈值 | -100~100 | 30 | 好感度低于此值派验收团（发现即袭击），否则派友好访客 |
| 行贿点数系数 | 0~5 | 0.5 | 行贿金额 = 任务点数 × 此系数 |
| 验收团行贿倍率 | 1~10 | 2 | 验收团（低好感派系）行贿金额的额外倍率 |
| 行贿/歌舞成功率 | 0%~100% | 50% | 挽回局面的基准成功率 |
| 社交影响 | 0~10 | 4 | 行贿成功率随行贿者社交等级浮动的百分点/级 |

## 依赖

- **空城计 本体**（必需）
- **Harmony**（必需）
- **RimWorld - Royalty**（必需，纪念碑任务属于皇家库；歌舞表演需要王座/谒见厅）

## 兼容性

- 适用于 **RimWorld 1.7**（Waylith 引擎 / .NET 10）。

- 访客检测仍为每 250 tick 一次、踏进内部即败露；但改为缓存的 Pawn / MonumentMarker 查找，不再对每个访客做全图扫描，轮询开销显著降低。

- 启用看破后，本体的「每日发现概率」设置会被隐藏（本体设置窗口会显示提示，指引你到看破设置中调整「访客每日到达概率」）。
- 看破通过运行时补丁拦截本体逻辑，**不修改本体任何文件**，可随时独立启停。
- 支持本地化：简体中文、English、日本語。

## 作者与许可

作者：**PooiWoop**

本 Mod 为开源项目，代码基于 MIT 许可证发布。

---
---

# Empty Fort: Discernment (空城计:看破)

> "Between appearance and truth, the human heart is hard to read." — Fake it all you want, but a visitor will know at once.

## Introduction

This is an **extension mod** for "Empty Fort Strategy" (空城计). It requires the base mod. Once enabled, the base mod's "daily discovery chance during the protection period" is replaced by a brand-new **visitor-based discernment** mechanic:

The commissioning faction no longer "sees through" your empty fort out of thin air — instead, they send visitors to inspect your colony in person, based on the **daily visitor arrival chance** (default 5%, adjustable). The visitors walk up to the monument, and once they **step inside the building**, they find it completely empty — the Empty Fort is exposed on the spot.

Facing the visitors, you are not helpless: you can **bribe** them, or — once unlocked — put on a **Grand Performance**, with a chance to make them leave satisfied and keep your deception alive.

## Core Mechanics

### Visitor-Based Discernment (replaces the base daily discovery)

- While enabled, the base mod's "daily discovery chance during the protection period" no longer applies; instead, each day the "daily visitor arrival chance" decides whether visitors are sent.
- Visitor discernment applies to **ALL monuments using Empty Fort mode** (the base "size threshold" slider is kept only for compatibility and no longer affects triggering).
- Visitors enter from the map edge and head toward the monument interior; if any visitor **steps into the interior**, the Empty Fort is exposed.

### Faction Reactions (depending on goodwill)

| Faction goodwill | Team sent | When exposed |
|------------------|-----------|--------------|
| Below threshold (default 30) | **Inspection Team**: roughly as many pawns as the current raid points allow (cap 50) | Turns into a **raid immediately**! |
| At or above threshold | **5 friendly visitors** | Disappointed retreat; no attack |

### Ways to Salvage the Situation

#### Bribe

- Click the "Bribe" button on the monument or on a visitor (visitors show a "?" marker to indicate they are interactable).
- Cost = **quest points × bribe point factor** (default 0.5; Inspection Teams cost ×2 extra) and you must **send a colonist to physically walk up to a visitor** to complete the bribe.
- Success chance is based on **Social 5 as the baseline** (= bribe/performance success rate, default 50%); each Social level above/below adjusts by the "Social impact" percent per level (default 4%), capped between 10% and 100%.
- Silver is deducted from the **entire colony** (not limited to trade-beacon range); silver in stockpiles, shelves, and on the floor all counts.
- On success, the visitors leave, the Empty Fort remains undiscovered, and the **quest continues**.

#### Grand Performance

- A post-technology: first research the base "Empty Fort Strategy", then research the "**Grand Performance**" technology (400 points).
- Requires a **throne room** to actually perform (a letter notifies you when the research unlocks).
- Click the "Grand Performance" button on the monument or on a visitor; success chance = bribe/performance success rate (default 50%).
- On success, the visitors leave, the Empty Fort remains undiscovered, and the **quest continues**.

## Settings

| Setting | Range | Default | Description |
|---------|-------|---------|-------------|
| Monument size threshold | 0~100 | 13 | Legacy option kept for compatibility; no longer affects triggering while Discernment is active |
| Daily visitor arrival chance | 0%~100% | 5% | Daily chance to send visitors during protection; 0% = never send visitors |
| Low goodwill threshold | -100~100 | 30 | Below this: inspection team (raids on discovery); at/above: friendly visitors |
| Bribe point factor | 0~5 | 0.5 | Bribe cost = quest points × this factor |
| Inspection team bribe multiplier | 1~10 | 2 | Extra multiplier on bribe cost for inspection teams (low-goodwill factions) |
| Bribe/performance success rate | 0%~100% | 50% | Base success chance to salvage the situation |
| Social impact | 0~10 | 4 | Success-chance adjustment per Social level of the briber |

## Dependencies

- **Empty Fort Strategy (空城计) base mod** (required)
- **Harmony** (required)
- **RimWorld - Royalty** (required; monument quests are from Royalty, and the Grand Performance needs a throne)

## Compatibility

- Requires **RimWorld 1.7** (Waylith engine / .NET 10).

- Visitor detection still runs every 250 ticks and triggers as soon as a visitor steps inside, but now uses cached Pawn / MonumentMarker lookups instead of full-map scans per visitor, greatly reducing polling cost.

- While Discernment is enabled, the base mod's "daily discovery chance" setting is hidden (the base settings window shows a note directing you to the "daily visitor arrival chance" in Discernment's settings).
- Discernment intercepts the base mod's logic at runtime via patches — **it does not modify any base-mod files**, and can be enabled/disabled independently.
- Localization: Simplified Chinese, English, Japanese.

## Author & License

Author: **PooiWoop**

Open source project; the code is released under the MIT License.

---
---

# 空城計:看破 (Empty Fort: Discernment)

> 「虚実のあわい、人の心は測りがたし。」—— 偽りは長く続かない。訪問者が来ればすぐに分かる。

## 紹介

これは「空城計」の**拡張MOD**です。ベースMOD「空城計」の導入が必要です。有効にすると、ベースMODの「保護期間中の1日あたりの発見確率」が、新しい**訪問者による看破**メカニズムに置き換わります：

依頼派閥はもはや「いきなり見抜く」のではなく、**「訪問者の1日あたりの到着確率」**（デフォルト 5%、調整可）に従って訪問者を派遣し、実際にコロニーを視察させます。訪問者は記念碑へと歩き、**建物内部に足を踏み入れた瞬間**、中が空っぽであることを見破って空城計が露見します。

訪問者に対しても、手をこまねいているわけにはいきません。**賄賂**を試したり、研究で解放される**歌舞表演**を披露したりすれば、確率で彼らを満足させて去らせ、欺瞞を維持できます。

## 核心メカニズム

### 訪問者による看破（ベースの1日あたり発見を置き換え）

- 有効中は、ベースMODの「保護期間中の1日あたりの発見確率」は無効になり、代わりに「訪問者の1日あたりの到着確率」で訪問者を派遣するかどうかを毎日判定します。
- 訪問者による看破は**空城計を採用したすべての記念碑**に適用されます（ベースの「サイズ閾値」スライダーは互換用に残っているだけで、発動範囲には影響しません）。
- 訪問者はマップ端から進入し、記念碑内部へ向かいます。**内部の空地に足を踏み入れたら**空城計が露見します。

### 派閥の反応（友好度による）

| 派閥の友好度 | 派遣される部隊 | 露見時 |
|--------------|----------------|--------|
| 閾値未満（デフォルト 30） | **査察団**：現在の襲撃ポイント相当の人数（上限50） | 即座に**襲撃**に転じる！ |
| 閾値以上 | **友好訪問者5人** | 失望して撤退。攻撃はしない |

### 挽回手段

#### 賄賂

- 記念碑または訪問者を選択して「賄賂」ボタンをクリック（訪問者の頭上には「?」マークが表示され、操作可能と分かります）。
- 費用 = **クエストポイント × 賄賂ポイント係数**（デフォルト 0.5。査察団はさらに ×2）で、**コロニストを指定して実際に訪問者の元へ歩かせて**賄賂を完了させます。
- 成功率は**社交5が基準**（＝ 賄賂/歌舞の成功率、デフォルト 50%）で、社交が1高くなるごとに「社交の影響」ポイント（デフォルト 4%）だけ上がり、低くなると下がります（最終は10%〜100%）。
- シルバーは**コロニー全体**から差し引かれます（交易ビーコン範囲に限定されません）。倉庫・棚・床のシルバーも使えます。
- 成功すると訪問者は去り、空城計は露見せず、**クエストは続行**します。

#### 歌舞表演

- 後置テクノロジー：まずベースの「空城計」を研究し、その後「**歌舞表演**」テクノロジー（400ポイント）を研究します。
- 実際に使うには**謁見の間（玉座）**が必要です（研究完了時に案内レターが届きます）。
- 記念碑または訪問者を選択して「歌舞表演」ボタンをクリック。成功率 = 賄賂/歌舞の成功率（デフォルト 50%）。
- 成功すると訪問者は去り、空城計は露見せず、**クエストは続行**します。

## 設定

| 設定項目 | 範囲 | デフォルト | 説明 |
|----------|------|------------|------|
| 記念碑サイズ閾値 | 0〜100 | 13 | 互換用の残存項目。看破有効中は発動範囲に影響しない |
| 訪問者の1日あたりの到着確率 | 0%〜100% | 5% | 保護期間中、毎日訪問者を派遣するか判定。0% = 訪問者なし |
| 低友好度閾値 | -100〜100 | 30 | 未満なら査察団（発見で襲撃）、以上なら友好訪問者 |
| 賄賂ポイント係数 | 0〜5 | 0.5 | 賄賂額 = クエストポイント × この係数 |
| 査察団の賄賂倍率 | 1〜10 | 2 | 査察団（低友好度派閥）の賄賂額への追加倍率 |
| 賄賂/歌舞の成功率 | 0%〜100% | 50% | 状況挽回の基準成功率 |
| 社交の影響 | 0〜10 | 4 | 行賄者の社交レベルごとの成功率変動（%/レベル） |

## 依存関係

- **空城計 ベースMOD**（必須）
- **Harmony**（必須）
- **RimWorld - Royalty**（必須。記念碑クエストは Royalty 由来、歌舞表演には玉座が必要）

## 互換性

- **RimWorld 1.7**（Waylith エンジン / .NET 10）対応。

- 訪問者の検出は従来どおり 250 tick ごと、内部に踏み込んだ瞬間に露見します。ただし Pawn / MonumentMarker をキャッシュして参照するよう変更し、訪問者ごとの全マップ走査を廃止したため、ポーリング負荷を大幅に削減しました。

- 看破を有効にすると、ベースMODの「1日あたりの発見確率」設定は非表示になります（ベースMODの設定画面に、看破の「訪問者の1日あたりの到着確率」を調整するよう案内する注記が表示されます）。
- 看破はランタイムのパッチでベースMODのロジックを差し替えます。**ベースMODのファイルは一切変更しません**。独立して有効/無効にできます。
- 対応言語：簡体字中国語、English、日本語。

## 作者とライセンス

作者：**PooiWoop**

オープンソースプロジェクトです。コードは MIT ライセンスで公開されています。

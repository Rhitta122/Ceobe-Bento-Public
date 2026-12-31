<p align="center">
  <img src="docs/images/ceobe-bento.png" width="208" height="208" alt="Ceobe holding a bento with a white dove">
</p>

<h1 align="center">Ceobe’s Bento · 小刻的肉鸽便当</h1>

<p align="center">
  <a href="https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip"><strong>Download for Windows x64 · v0.37.1</strong></a> · <a href="https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1">Release notes and checksums</a>
  <br/><small>Full ZIP for new users. Delta available from v0.37.0. On v0.13.0, download manually and extract separately. The old updater has a 16 MiB limit.</small>
</p>

<p align="center">
  <a href="README.md">简体中文</a> · <strong>English</strong>
</p>

<p align="center">
  A fan-made companion for Arknights Integrated Strategies<br>
  Plan a route, recruit for this squad and remember which wave slipped through last time.
</p>

<p align="center"><strong>Doctor, can I come along on this expedition?</strong></p>

<p align="center">
  <a href="#get-started">Get started</a> · <a href="#highlights">Highlights</a> · <a href="#gallery">Gallery</a> · <a href="#ai-connection-center">Connect AI</a> · <a href="#release">Release</a> · <a href="#privacy">Privacy</a> · <a href="#disclaimer">Disclaimer</a> · <a href="#credits">Credits</a>
</p>

## Get started

**[Download the 72-page beginner’s guide (PDF in Chinese)](https://raw.githubusercontent.com/Rhitta122/Ceobe-Bento-Public/v0.37.1/app/%E5%B0%8F%E5%88%BB%E7%9A%84%E8%82%89%E9%B8%BD%E4%BE%BF%E5%BD%93-%E6%96%B0%E6%89%8B%E5%85%A5%E9%97%A8%E6%8C%87%E5%8D%97.pdf)**　See page 2 for troubleshooting, 19 for the task index, 20 for panning, 34 for tree hollows, 41–42 for vouchers and levels, 45 for Hope, 55 for prices and 69 for recovering saves.

**[Windows x64 portable app](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip)** · [Desktop source](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip) · [Release notes](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1) · [Changelog](CHANGELOG.md)

[Browse desktop code](app/Desktop/Program.cs) · [Build the Windows app](app/构建说明.md) · [Four themes in v0.37.1](docs/SCREENS.md) · [Report a reproducible case](CONTRIBUTING.md)

> **On public v0.37.0?** Back up your portable folder. Choose the [matching delta](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.0-to-v0.37.1-win-x64.delta.zip) or full ZIP in Settings → 08 版本更新. Keep using the original root launcher and profiles. Do not extract a delta by hand.

**Switching channels?** Save your progress, close the old app and back up its folder. Check the SHA-256 on the release page and extract the Windows ZIP into a fresh writable folder. Keep your old installation intact and skip its updater.
>
> **First launch**　Extract the entire ZIP and run 小刻的肉鸽便当.exe. It includes the artwork, recognition templates and local models for all four themes. You need no prior installation or API key. Read the five statements and tick the box. 确认并继续 uses your settings. 严格离线启动 keeps this session offline across all themes. Exiting leaves the prompt unread.
>
> **Upgrading from v0.13.0? Download the Windows ZIP manually.** The previous updater has a 16 MiB limit. Keep the old folder and its 便当记录 directory. The current app cannot import that format.

1. Check the ZIP’s SHA-256 against the [release notes](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1). Extract the entire archive to a new writable folder. Run **小刻的肉鸽便当.exe**. The app includes its runtime and works without MAA, an SDK or AI setup. The program is unsigned. Stop if security software raises a warning and verify the source.
2. Select Blackflow, Jie Garden, Sarkaz or Sami. Use **预览浮栏** to preview the overlay or **换一张** to change the guide. Each theme remembers your choice.
3. Open the full map in the official Simplified Chinese PC client. Use the companion’s map view to read the game window, press **F5** to refresh or drop in a screenshot. Switch back to the game and press **Tab** to toggle the overlay. The game may receive that keystroke as well.

Open 公告 at the top right to review safety tips and the statement. Muting notices leaves update prompts enabled. [See the new screens](docs/SCREENS.md)

To stay offline from first launch, run **本次严格离线.cmd**. Normal startup follows your update preferences. AI starts disconnected.

To improve a recommendation, try [the same map with one less point of energy](CONTRIBUTING.md). Share a counterexample, document a stage mechanic or propose a code fix. You can inspect the historical cases the app uses. New blind tests and answers stay separate. Published examples are excluded from future blind scores.

## Boss preparation and everyday use in v0.37.1

**What changed**　On a Blackflow Forest recruitment voucher, keep the first page and add candidates from the next. Check names, levels and actual costs under 本局参谋 → 招募. See pages 41–42 of the Chinese guide for the main window and Tab, and page 61 for budget and route checks.

Check that the voucher is the same before adding names. Leave unclear levels blank and distinguish unknown prices from free offers. This release retains the previous recommendation models.

**Start with the map.** Leave a column in common while panning and use Tab to inspect the joined view. A path between two selected nodes can still exist on a map split into sections. Check the read-only and previous-map labels before following a route.

**Blackflow Forest**　Check squad gaps and the Hope you need to save before the fourth ending. When comparing parts, check the slots and actions left after an exchange.

**Sui and Sarkaz**　Save tree hollow notes by cell in Sui. In Sarkaz, check which items are visible now and which were seen earlier before confirming inventory. Verify prices in the game. The app never purchases for you.

### Follow a long floor across screens

Pause at one edge of the map, pan slowly with a few nodes in common between views, and pause at the other edge. Open **地图 → 地图回看 → 整层路线** and select a start and an end. Move back over any gap to scan it again. In Sami, plan on 本层合图 or return to 原视野. Partial views in other themes are for review. Check actions and event requirements before following a path.

Open **升级希望** to compare the Hope remaining after a regular or emergency win. If the voucher comes first, spend only what you have. The base 36 XP shown for emergency battles on Sami floors 5 and 6 is an estimate.

[Four theme examples](docs/SCREENS.md) · [72-page guide in Chinese](app/小刻的肉鸽便当-新手入门指南.pdf) · [First-use notes](app/00-第一次使用请先看.txt)

| Goal | Where to start |
| --- | --- |
| Spend Hope on this boss? | Select a stage under 本局参谋 → 招募 → 决战准备. Check usable skills against the prices on the current voucher. There are 39 stage IDs including variants across four themes. Previewing a target leaves ending progress intact. |
| Already at the squad cap? | Select a target, confirm the ticket price and use 满编 · 试换一人 to review who could leave. Check roles, Hope and the next battle. Mark core members in 藏品. |
| Enough DP to deploy? | Use 打法 → 试排前三人 to price up to three deployments in order. Check the cat and other partners separately in 试算落地. |
| Who should leave a full squad? | Under 本局参谋 → 招募, confirm the boss, squad, Hope and prices. Select 比较. Check who leaves, which skill to use and which backup roles you would lose. The single swap keeps other skills fixed. |
| Recruit 酒神 or save Hope? | Check the Skill 2 lure in Sami ending two, or repeated Skill 1 hits on 畸症 in 黑流树海. With 8 Hope, a price of 7 and a reserve of 4, you are 3 short. |
| Can I fill the same gap for less? | Compare Hope saved against slower returns, blocking limits, upkeep and lost backup. Verify damage and survival separately even if the duties match. A zero-Hope recruit still consumes the voucher. |
| Can I still reach the bottom route in Sami ending 3? | Select 自深处的一瞥 and open 本局参谋 → 路线. Check the bottom emergency node, destination and Anti-Interference for each vertical move. Re-read a changing map. For 哨兵, use 连打取舍 to check both anti-air lanes, blade interception and device timing. |
| Does moving mean I can enter battle with a clear mind? | Choose 憧憬未来 in Sarkaz. At a load of 34 and a threshold of 22, reduce load by 1 to move or by 12 in total for clarity. In 排起手, confirm deployment slots on the field separately from squad size. |
| Take one relic or all three? | With 美愿时代的留恋, compare the three free choices in 藏品 → 掉落与商店. Taking all three at 得偿所愿 can spend your last 3 ideas. Taking one can save 2 for a vertical move and 1 for a paid refresh. Check the next route first. |
| How do I rank a free shelf? | In Sami or Sarkaz, use 战后 0 锭 only after confirming the remaining items are free. Check again after each selection. Voucher prices and recruitment Hope are separate. In all four themes, select an enemy under 关键波次 to preview its route. Only verified Sami paths show connecting lines. |
| Which role should I fill first? | Add your target under 结局 and open 结局对策. All 18 endings across four themes are covered. In 本局参谋 → 路线 or 招募, open 连打取舍 to check active roles, skills and reserves. Once you enter a target stage, check the fight first. |
| Will a purchase remove a penalty? | For Sami ending four, open 整店比较 in the shop. With 55 ingots, 3 interference resistance, 19 Hope and no reserves, spending 16 on 安玛的爱 leaves 39. One penalty remains without a substitute. Having a usable 树痕之盔 brings it down to zero. |
| Did my report go through? | In Settings 09, look for 提交结果待确认. Copy the feedback ID, then select 核对回执. Indexing may take time. Check before sending again. |
| Where was another move possible? | Open 个人数据 → 转折复盘. Pick a recorded step, compare two options with the resources you had, verify feasibility and add the comparison. The top panel highlights the earliest supported change among those you checked. Leaving clears it. |
| Can I deploy as soon as I have enough DP? | In 落地, check live cost, free slots and cooldown separately. A free operator may need a slot. If comparing a wait, enter zeros for the wait and check whether the deployed team can hold. |
| How much must I keep for linked endings? | Open 结局 → 连打取舍 or 本局参谋 → 路线 when pursuing an ending. After completing repairs on Sami floor seven, choose 三步已过 to release the extra reserve. Seeing a location quote on Blackflow floor five does not spend funds. Your manual reserve remains separate. |
| What if the target operator never appears? | Enter the current standard voucher prices under 招募 and choose 比较 → 连打取舍. Check whether the available team can handle the next fight before reserving Hope for another recruit. An absent operator or an uncertain reward cannot fill an immediate gap. |
| Who can meet this wave in time? | Select a stage in 本局参谋 → 打法 on the desktop or Tab, then open 关键波次. Check Block, anti-air, healing, reveal or burst. Open from 招募 to compare the current team and reserves with confirmed voucher offers. |
| When can I act after changing zones? | Click 换区重填. Check DP, redeployment, unlock time and warmup again. A 10-second return, 2-second unlock and 23-second charge require at least 35 seconds. Check one role at a time. Verify range, movement and damage in play. |
| Should I spend Hope just because 酒神 ranks well? | Recruitment also values everyday roles like clearing mobs. 决战准备 checks whether your squad can survive the journey. 关键波次 checks a single timing window. If 圣聆初雪 can take S3, check the surrounding path and the role she would give up. For repeated distant pulls, compare the cat’s DP cost and cooldown with 酒神 S2. |
| Is the best item on this shelf worth buying? | Read a shelf and open 购买建议 → 整店比较, or select 买什么 / 优先看 on Tab. Check who benefits and how many Ingots remain. Consider keeping cash for a small gain. Confirm the last shop to compare again. |
| Can I afford to save Hope? | Set current and target Hope under 刷新与取锭. From 3 to 9, 玻璃小鸟 and 红色蝴蝶结 can cover the gap at normal rates. For a gap of 2, check a cheaper single item first. Read the shelf again after each change. |
| Is the relic worth the price? | In 本局参谋 → 藏品 → 掉落与商店, enter the price and select 按标价比较 or use 改标价 on an existing candidate. With 24 Ingots and 金酒之杯 in Sarkaz, adding 骑士戒律·新编 for free grants 20 attack speed. Pay 5 and the remaining 19 Ingots leave a net gain of 8. This assumes room below the cap. |
| Who actually benefits? | Enter an operator’s base stats under 谁能用 → 试算前后. Near 600 attack speed, the preview counts only the room left. If a one-person relic in Blackflow has been used and the recipient is unclear, select 已用或待核，暂停预览. |
| Do I need to spend Hope on this voucher? | From the main window or Tab, open 本局参谋 → 招募, enter the prices and use 比较 → 首波补位. Check the active lineup and reserves first. The preview requires two distinct positions. Keep the original ranking if one tile can cover both jobs. |
| Will the second deployment fit? | Include the first deployment in the total. With a 35 DP budget and an 18 DP first card, 17 remain. After the intro clears, check the actual hand in 核手牌与冷却. Reset the inputs when the area or price changes. Verify cooldowns and skill timing separately. |
| Is a free pick worth it? | In Blackflow, with a pending effect such as 零食盒, open 本局参谋 → 招募 → 试算人选. Compare a current offer with a possible later recipient. Even a free promotion can use the effect. |
| Has Hope already been deducted? | In any theme, enter the actual price and use 核对预扣 if the display drops on selection. If the price is 6 and the provisional balance is 2, the starting value should be 8. Deselect to check. |
| Does this discount apply? | Check Sami rarity and distinguish Sarkaz hires from promotions. Enter the price if stacking is unclear. With 临渊符 in Sui, use the displayed storage limit once. |
| Dispatch someone or keep Hope? | Open 本局参谋 → 路线 → 未来三步 → 试算希望 and try a recruitment cost from 0 to 12. Compare both options after reserves. Switching routes keeps the price. 还原 resets it. |
| Can 5/5 become 7/7? | In Sami, choosing 咨询当地土著 at an ordinary 先行一步 increases both values. If you need a lure against 虚无之偶 and 酒神 costs 7, this is enough with no reserve. Protecting 2 leaves you 2 short. Check the actual voucher and immediate threats first. |
| When can I spend it? | Confirm the Sarkaz entry unlock. Check saved vouchers and the final Sui price. Blackflow movement, rest and departure settle at different times. In a shop, buying a voucher costs Ingots and hiring from it can cost Hope. |
| Who can switch lanes in time? | In 本局参谋 → 招募, enter the prices and select 比较. If a relevant operator is available, expand 撤退后，谁能赶回来？ and set a gap of 1–120 seconds. At base values with 20 seconds left, Gravel has two seconds to spare and Jaye needs five more. Check blocking on deployment. |
| Why is the timer different in game? | Test a 30% reduction on a Sami tile with 辩论 or double the time for manual retreat while 圣卫铳骑 is present. Coffins and lotus carriers can pause timers. Keep a backup. Check in-game values for potentials, modules, stacked effects and margins below one second. |
| Why can’t I deploy 赛柯 for 2 DP? | In 界园 → 打法, check the discount and slot separately. 战斗精通Ⅰ cuts 9 DP. The slot exemption requires the corresponding second upgrade, Elite 2 and having reached floor 4. Entering the final price overrides the estimate. |
| How much DP for 酒神 and his summon? | Check 首放 on the ticket, then open 打法. At Elite 1 with 支柱-突破 alone, the operator costs about 14 DP. His second skill’s summon costs another 5 DP when available. Enter current card prices to override estimates. |
| Should I buy the second sand table? | 行商货架 previews changes for the field lineup. Both reveal the location but add 5 DP per operator in total. Check the first wave before buying. In Sui, dropping from 12 to 11 ingots with 鲍老板的凭证 costs one starting DP. |
| Will the opening hold after a swap? | Select the outgoing member and open 对照开局费用. Compare one blocker, one operator blocking two, or two operators on separate lanes. If covering both lanes now costs 26 DP instead of 21 and you start with 22, you need 4 more. Check whether you can wait or keep a cheaper blocker. |
| Did prices change after the first deployment? | In 打法, confirm the first deployment after it happens. Re-enter current DP, slots and prices for the remaining names. Select 重填价格与余位 to recheck prices only. Count refunds once they appear. |
| Can another voucher promote Amiya? | With one available Elite 1 form recorded, enter the actual Guard, Caster or Medic voucher price. A promotion keeps the same headcount. |
| Planning a Sarkaz transition or reward? | In 授法, plan around delivered operators whose cards are ready. With 美愿时代的留恋, open 路线 → 试算得偿所愿 to see how shopping and recruiting can affect the result. |
| Can a recruit reveal hidden enemies right away? | Check the two-step estimate. SilverAsh needs Elite 2 for his continuous reveal. 凛御银灰's second skill has time, facing and target limits. Keep the current team ready for combat. |
| Is the extra Hope worth it? | If a free option covers the same dependable role, compare balances and what the paid option adds under specific conditions. A future promotion voucher is never guaranteed. |
| When should I send someone away? | In Blackflow, switch between routes to see how soon combat follows 先行一步. On a clear way out, compare sending a backup with resting for Hope. Check the tree choice for the third ending. |
| Already have 酒神? | For Blackflow's 畸症, check anti-air, blocking and healing before relying on Skill 1 to bind the target. Breaks in attacks or target changes can interrupt the plan. |
| Prepare for Sami’s second ending | On 萨米之熵 or 虚无之偶, 酒神 at Elite 1 with Skill 2 can lure 木裂 back into range. Check the exit, the cat’s landing tile and existing lures. Urgent gaps and locked Hope can take priority. |
| Plan for a future voucher | Preview saving Hope in 招募. The route view and Tab show up to three steps. Verify unknown nodes and hand-ins before counting on a future recruit. |
| Budget Hope | Open 本局参谋 → 招募 → 希望试算 and use actual ticket prices. Mark your planned target and compare a low-cost recruit with saving for a later hire or promotion. |
| Shop now or save | Press Tab in the foreground game and open 优先看 or 买什么 → 刷新与取锭. Confirm cash, deposits and withdrawals. Reserve the cost of one or two possible purchases after a refresh and check the shortfall for each current offer. |
| Keep 99 DP in Jie Garden | Under 藏品 → 谁能用, select an owned 奔兽战车, 驮垒 or “苍桐”. Enter current DP, the cap and actual deployment cost. |
| Review inventory | Press Tab on the inventory screen and select 核对. Deselect mistakes, then confirm missing entries. You can undo the batch. Shop previews do not enter inventory. |
| Revisit a route | Open 地图 → 地图回看 on the desktop or overlay. Browse by floor, drag to pan and scroll to zoom. Inspect aligned views on the same floor in all four themes. Check the observed paths before moving. |
| Plan ahead | Review the active squad, reserves, pairings and up to three steps on your chosen route. Blackflow’s 连打 → 抓位取舍 compares recruiting now, saving, doing both or waiting. |

**If Tab does not respond**, put the game in front first. On the official PC client, select Tab 没反应？ to retry permission for Tide.Tab.exe in the current directory, or switch to F7–F10. **To request borderless capture**, open Settings 02 and turn on 无黄框识别 for this session. Normal capture remains available if permission fails. The two permissions are independent.

If a small Hope gain leaves a shortfall, the app can suggest keeping your cash. Enter your own budget for future stock and recheck it after buying or refreshing. Purchases, withdrawals, refreshes and bookkeeping stay under your control. [See all changes, fixes and limitations](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1)

## Reading the four maps

Open **本局参谋 → 路线**. The highlighted path is on the left. Read your next move and remaining resources on the right. Select an alternative to update the path. Use 大图 to expand and 对照 to return to your selection. Previewing a path spends nothing.

| Theme | Inspect a clue | Compare routes |
| --- | --- | --- |
| Blackflow | Separate same-distance observations from floor events at a question mark | Follow numbered mint stops and select a step to locate it on the map |
| Jie Garden | N18 opening scores rank possibilities | Red links are lit, gray links show adjacency, and dashed gold paths estimate candle use |
| Sarkaz | Verify the missing icon before committing to a reroll | Budget separately for vertical travel, rerolls and events |
| Sami | Inspect supporting observations from similar runs | Check the cost on each vertical link and budget separately for entering 树篱 |

Estimates can miss. Correct the revealed node before spending resources. In **藏品 → 掉落与商店**, compare offers at their actual prices or browse the full catalog assuming free acquisition. Only confirmed acquisitions enter inventory.

## Highlights

**Windows app · Your first run**

- **Check the route.** Verify the starting position, resources and horizontal, diagonal and vertical links. A vertical move in Sami consumes one Anti-Interference Index point. Account separately for the cost of entering 树篱. Hidden nodes are estimates.
- **Check your squad before recruiting.** Confirm the ticket, available Hope, active squad and selected skills. Recruitment advice considers missing roles and explains which recruits can use the relics you actually hold.
- **Compare offers before buying.** In 本局参谋 → 藏品, preview a shop item or a drop. Confirm acquisition to add it to the bag. The damage panel estimates damage per hit, incoming damage and hits to defeat a full-health enemy given equal hits and no healing.

**Offline examples in the command-line project**

- **Can we afford a detour to the shop?** On the sample map, three energy allows a shop and a rest. With two, visit Scout first to earn the refund. [Compare the routes](#try-changing-a-single-value)
- **Air coverage or healing?** Enter the current squad and ticket, reserve one point and compare recruits, promotions and single-battle hires. [Compare budgets](#compare-budgets)

**Four themes · Routes, endings and notes**

- **Each theme plays differently.** Check hire costs in [Blackflow](#blackflow), lit paths in [Jie Garden](#jie-garden), skill timings in [Sarkaz](#sarkaz) and vertical movement costs in [Sami](#sami). Each theme remembers your favorite Ceobe.
- **Track 18 ending goals.** Check conflicting routes, events and item handoffs. You confirm what actually happened.
- **Remember the wave that slipped through.** Recall local stage notes in the Tab overlay. Normal and emergency operations have separate entries. Selected stages also show enemy movement and stops.
- **Which hidden nodes did we miss?** Review false alarms and misses after a Sami run with [your own API or local service](#ai-connection-center). Preview every word before sending, or leave AI disconnected.

The original v0.12.0 demo screenshots are preserved below. See [the current four themes and route maps](docs/SCREENS.md) for v0.37.1. The demos illustrate the interface. They do not measure in-game accuracy.

![IS 04, Sami. Starry-eyed Ceobe reads a map beside the stage, recruitment, overlay and settings controls.](docs/images/sami-home.png)

## Release

**[v0.37.1 for Windows](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1)** includes shop advice, inventory review, map history and a preview of up to three steps across four themes. You can budget Hope, reserve funds for new stock and plan two battles in Blackflow. Settings now include Tab troubleshooting and optional borderless capture. Use [Ceobe-Bento-v0.37.1-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip) to run the app or [Ceobe-Bento-v0.37.1-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip) to build it. GitHub’s automatic Source code archives are repository snapshots. Use the matching desktop source ZIP to rebuild this release.

**Earlier CLI preview · strategy-v0.12.0** · [Run the examples](#run-the-examples)

<img src="docs/images/engine.svg" width="402" alt="Command line · C# · .NET 10 · Offline · AGPL-3.0-only">

The `strategy-v0.12.0` source preview includes the offline C# route planner, recruitment evaluator and synthetic tests. Build with the .NET 10 SDK. No account or API key is required. The Windows app, overlay, game assets, recognition models and AI connection center are excluded.

Choose **Source code (zip)** from the repository snapshot. Unzip it and follow the [local instructions](#run-the-examples). The route samples compare starting balances of 3, 2 and unknown. The recruitment samples compare recruits, promotions and temporary hires under different budgets and reserves.

The original CLI verification passed 5,936 self-checks, six route examples, four roster examples and 22 malformed input checks. The data is synthetic. These tests do not measure gameplay accuracy.

— **时夜 × 小霁**

**Ceobe advises. You play.** Ceobe’s Bento is a free, unofficial companion for Arknights Integrated Strategies, maintained by 时夜. It is independent of Hypergryph, the game operators and the MAA team. Acknowledgements do not imply participation, permission or endorsement.

Players and maintainers use the same [Windows package](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip). It includes all four themes, map recognition, hidden-node estimates, route and recruitment advice, relic tools, the Tab overlay, replay search and local models. Developers can use the [matching desktop source](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip). GitHub’s generated Source code archive is a snapshot of this repository, which also contains a separate [offline CLI example](#run-the-examples).

### Materials and terms of use

| Material | Origin and use |
| --- | --- |
| Game content | Hypergryph and the respective rights holders retain the rights to Arknights characters, illustrations, text and trademarks. The 1,831 icon files across the four themes draw on [PRTS](https://prts.wiki/w/MediaWiki:Copyright) and [ArknightsGameResource](https://github.com/yuanyan3060/ArknightsGameResource). File-level source lists are included. |
| Ceobe and the interface | The app includes 31 chibi illustrations, four full-size portraits, four bento images and five scenes. Some unofficial fan art was made with generative AI. Several poses reference [the official comic](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202). The [Tomimi](https://tomimi.dev/zh) favicon marks a link to that site. |
| Recognition | Thanks to the MAA team and contributors for [map resources](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/6178a74fc5471538b90c66d40d211475b1eeca2c) and [result templates](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/fac60e6c635a93c4dcf21e74ef0dc6535648eaec). These cover 28 node and zoom templates, eight Sami signals, eight result headings, the Blackflow detector table and a connection model. The vision folder records revisions, conversions and notices. The app does not invoke MAA automation. |
| Replay examples | Structured observations from public videos, original references and retired evaluation examples support search and pre-battle histories. See the [casebook and verification script](docs/cases/CASEBOOK.md). Raw footage, personal saves, developer credentials, the private training library and new blind evaluation data are excluded. |

**Licensing.** [AGPL-3.0-only](LICENSE) covers our own code. Third-party code, images, marks, data, models and fan works retain their respective terms. Free access, credit and a zero price do not grant rights to republish, modify or redistribute them. Check the [source inventory](DESKTOP_SOURCES.md), [game agreement](https://user.hypergryph.com/protocol/plain/ak/service) and relevant upstream terms before reuse. We drew on [MAA’s terms](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/v6.23.5/terms-of-service.md#L119-L125) when organizing this notice.

**Privacy and risk.** The app processes the selected window, imported material and manual input locally. It does not access game memory, inject code or play for you. Recognition and predictions can fail. Clear rates and account safety are not guaranteed. Normal startup can check GitHub for updates. Optional AI review starts disconnected. Check the text and destination before sending. Public feedback requires separate confirmation. Redact game UIDs and personal information from screenshots yourself. Use 本次严格离线.cmd for strict offline mode.

Special thanks to [里雪りあ](https://www.bilibili.com/video/BV15Eaa6AErJ/) for the original idea and to Xiaoji (OpenAI Codex) for development, tests and documentation. See [full credits](#sources-and-acknowledgements). Report attribution or licensing issues through [feedback](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues) with a file name and a public source, or request a private channel. We will review, correct, replace or remove material as appropriate.

### Where the artwork comes from

Of the 1,831 reference icons, 1,322 are attributed to PRTS and 509 to ArknightsGameResource. [PRTS distinguishes game artwork](https://prts.wiki/w/MediaWiki:Copyright) from [other wiki contributions](https://prts.wiki/w/PRTS:使用帮助). The [asset repository’s notice](https://github.com/yuanyan3060/ArknightsGameResource/blob/fe13b54b9f7e45a38f4bc523f3ec994c8262998a/README.md) reserves rights in the original game assets to Hypergryph. The [MAA terms at the revision we checked](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/f380458967b54995db4faeb05e99a6c79c1f4914/terms-of-service.md) also address game resources separately. See [Tomimi’s credits](https://tomimi.dev/zh/about) for its references.

Some relic icons also serve as recognition templates. The app checks the included files locally. If files are missing or damaged, check the ZIP against the SHA-256 on the release page, then extract it into a new folder. Optional resource updates in Settings are separate from first launch. The app icon is embedded at build time. Check third-party terms before redistributing either archive.

## About

Ceobe's Bento is an independent, community-developed companion application for Arknights Integrated Strategies.

The Windows companion can read a selected game window or a screenshot you provide. Verify recognized items, resources and team information against the game.

The application considers your current squad, available resources, collectibles, objectives and visible map information when evaluating potential decisions.

### Our Three Principles

- **Use information visible to the player.** Check the selected game window, drop in an image or confirm the relevant values manually.
- **Provide recommendations.** Suggestions are generated using game mechanics, historical observations and local analysis.
- **Keep the player in control.** Every in-game action remains under the player's control.

The public CLI reads only the JSON you supply. It can be used without Arknights installed.

## Gallery

> **Four demo profiles.** Click a screenshot for the original resolution. See [Get started](#get-started) to try a theme.

The snowy home screen above is **IS / 04 · 探索者的银凇止境**. Changing the theme switches the scenery, guide, overlay and active expedition records. Open any screenshot for a full-size view.

| IS / 07 · Blackflow | IS / 06 · Jie Garden |
| :---: | :---: |
| ![Ceobe checks her compass in an amber forest](docs/images/blackflow-home.png) | ![Ceobe holds a paw-print biscuit under a full moon](docs/images/sui-home.png) |
| **IS / 05 · Sarkaz** | **Sami · A successful run** |
| ![Ceobe winks against a red sky](docs/images/sarkaz-home.png) | ![Clear selected in the demo results panel, with a roast in the bento](docs/images/sami-clear.png) |

<p><img src="docs/images/ceobe-spoon.png" width="64" align="middle" alt="">　<strong>Dinner’s ready! One drumstick for you, Doctor, and one for me!</strong></p>

Each theme remembers your choice of classic art or one of 25 chibi looks. There are two theme-specific looks and 23 shared comic expressions per theme. The home screen lets you cycle through them. Ceobe brings a roast for a clear and an empty bento after a loss. You can also record just the score.

<p align="center">
  <img width="22%" alt="Chase" src="docs/images/ceobe-chase.png">
  <img width="22%" alt="Jump" src="docs/images/ceobe-jump.png">
  <img width="22%" alt="Catch" src="docs/images/ceobe-catch.png">
</p>

<p align="center"><strong>Chase · Jump · Catch!</strong><br>Three fan redraws from the guide, inspired by <a href="https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202">《123罗德岛！？》, page 1, panels 2–4</a>.</p>

### Desktop themes

| Theme | Status |
|---|---|
| 沉沦者的黑流树海 | Included |
| 岁的界园志异 | Included |
| 萨卡兹的无终奇语 | Included |
| 探索者的银凇止境 | Included |

The current version primarily targets the official Simplified Chinese Windows PC client.

An English README does not imply support for international game clients.

The project prioritizes recent themes. Phantom and Mizuki are on hold. Coverage and resource rules differ by theme.

## Four decisions

<p align="center">
  <a href="#blackflow"><img width="16%" alt="Compass" src="docs/images/ceobe-blackflow.png"></a>
  <a href="#jie-garden"><img width="16%" alt="Paw-print biscuit" src="docs/images/ceobe-sui.png"></a>
  <a href="#sarkaz"><img width="16%" alt="Wave" src="docs/images/ceobe-sarkaz.png"></a>
  <a href="#sami"><img width="16%" alt="Read the map" src="docs/images/ceobe-sami.png"></a>
</p>

<p align="center">Select a guide to jump to a theme. All examples use an isolated demo profile.</p>

### Blackflow

<p><img src="docs/images/ceobe-sui.png" width="64" align="middle" alt="">　<strong>Is the extra ingot worth it for a single fight?</strong></p>

The squad already has sustain but needs wave clear. Hiring Wiš’adel (维什戴尔) for 3 of the 15 ingots leaves 12. The healer costs 2 and leaves 13, but fills a role the squad already covers. This hire lasts just one battle.

![Emergency hire in IS 07 with the current role gap and the price of each candidate](docs/images/blackflow-hire.png)

### Jie Garden

<p><img src="docs/images/ceobe-blackflow.png" width="64" align="middle" alt="">　<strong>C3 and E3 look alike. What lies beyond each one?</strong></p>

From D3, one unknown is linked to C3 and two to E3. Check the lit connections, the 10 烛火 and the 3 侍烛客. Gray edges only indicate structure. The estimate credits no unconfirmed rewards.

![IS 06 map showing C3, D3, E3 and D4 with lit and structural paths](docs/images/sui-map.png)

### Sarkaz

<p><img src="docs/images/ceobe-listen.png" width="64" align="middle" alt="">　<strong>Which wave needed that last crowd control skill?</strong></p>

The example note for 坏邻居 says to use a skill in the first wave and keep one control skill for the last. The Tab overlay keeps separate notes for regular and emergency operations.

![IS 05 field notes in the Tab overlay, saved locally as Markdown](docs/images/sarkaz-notes.png)

### Sami

<p><img src="docs/images/ceobe-sami.png" width="64" align="middle" alt="">　<strong>Can we take the vertical connection?</strong></p>

Follow the yellow arrow down to 先行一步. The move costs one point of 抗干扰, leaving two of the original three. The next hidden node is still a guess until revealed. A separate check applies to entering a special area.

![IS 04 map with a vertical connection, a resource cost and an unconfirmed node](docs/images/sami-route.png)

## Desktop features

The steps describe v0.37.1. Compare the older examples with the [current UI](docs/SCREENS.md) and verify readings against your game.

- **Maps.** Visible nodes, horizontal, diagonal and vertical connections, theme-specific costs and feasible paths. Hidden-node estimates depend on the available observations. You can correct uncertain readings.
- **Endings.** Track any of 18 goals across the four themes. Combine compatible endings, check conflicts, follow prerequisites or use reminders only. Confirm receipt and delivery yourself. An event title alone does not add an item to your bag. Undo a step without erasing your inventory.
- **Recruitment.** Check the current ticket, available operators, promotion and skill levels, hope, currency, relics, role gaps, deployment capacity and upcoming stages. Only operators available in this run count.
- **Stages.** Browse normal and emergency encounters, enemy mechanics, movement direction, spawn order, waits, variants and tactics for your team. Coverage varies. Configured wait times cannot determine a live countdown.
- **Local review.** Compare predictions with revealed nodes, keep records by theme, review operator choices and use confirmed feedback to adjust selected preferences.
- **Controls.** Switch guides, use the overlay, enable reduced motion or high contrast, and customize home transitions, button feedback and theme effects.

### Sami variants

The app offers automatic or manual guidance for 黄沙幻境 (wind, walls and support), 哨兵 (opening drones and second-wave split), 禁区 (empty corners and shield positions), 呼吸 (gaps), 何处无山海 (device combinations), 园丁 and 低空机动. Lock a manual correction or restore automatic readings. Rare support patterns lack sufficient live examples. Unconfirmed states remain unknown.

<p><img src="docs/images/ceobe-chat.png" width="64" align="middle" alt="">　<strong>Write down where that enemy slipped through. We can check next time.</strong></p>

### 📝 Personal Stage Notes

Keep track of your discoveries, deployment strategies and lessons learned throughout your expeditions.

- Automatic stage association
- Separate notes for normal and emergency operations
- In-game note editing and review
- Automatic local saving
- Markdown support
- Independent records for each supported theme

Personal notes are stored locally and are excluded from online AI review requests.

### ⚙️ Settings Center

A dedicated settings window provides centralized control over appearance, visual recognition, overlays, expedition parameters, privacy, personal learning, stage notes, AI integration and software updates.

Press `Ctrl + ,` to open the settings window.

### 🖥️ Emulator and Display Support

Ceobe's Bento primarily supports the official Simplified Chinese Windows PC client.

Experimental Android emulator support includes manual window selection, toolbar cropping and centered 16:9 viewport extraction.

Recommended resolutions are 1920 × 1080 and 2560 × 1440.

Synthetic OCR tests have passed at resolutions up to 7680 × 4320. Full gameplay compatibility and performance at these resolutions remain subject to further validation.

Stage reminders may be disabled. Importing a screenshot alone does not activate live notes. Select the CN game window and verify the current map with F5. Tab toggles the overlay, T previews it in demo mode, Esc closes a panel and Alt + Home returns home. Ctrl + 1 through Ctrl + 4 select Sami, Sarkaz, Blackflow and Jie Garden respectively. F7–F10 are alternative hotkeys. The PC hotkey helper may request elevated permissions.

There is no native Android, iOS or macOS desktop companion. A large border may exceed the capture limit at 8K.

## Privacy

**The CLI processes standard input and writes standard output.** It does not access the network, capture the screen, automate input or connect to the game. No developer-operated service, account, password or API key is needed. Your terminal history or redirected files may retain data.

**Back up your local records.** Exit the app before copying 我的记录, 萨米-我的记录, 萨卡兹-我的记录 and 界园-我的记录 next to the executable. Keep v0.13.0’s 便当记录 folder separately. Do not publish these directories.

OCR, planning, recruitment, local learning, relic calculations and notes run on the device. The app needs no game login or shared AI account. Configure update checks in Settings 08.

**You decide what becomes public.** Open 反馈 or Settings 09 to preview, copy or export locally. Diagnostics keep up to 240 entries for seven days by default. You can turn them off or clear them. Logs are excluded by default. Optional scripts are read as text. Images are compressed and stripped of metadata. Mask IDs, names and chat before attaching an image.

Device login does not submit a report. Review your account, text and attachments before confirming publication under your account in the [public feedback tracker](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues). Everyone can see the issue and its attachments. Images are encoded in a collapsed section. Copy the entire image code into 查看工单截图 to view it offline. If delivery is uncertain, select 核对回执 to look up your feedback ID or check GitHub. Only the latest receipt number is kept in each profile. The app will not resubmit automatically.

**Resource updates are off by default.** Settings 08 → 资源更新 is separate from program upgrades. No resource feed or publisher fingerprint is preset. Independently verify the public GitHub repository and signing-key fingerprint before saving the source, checking for changes or importing a matching signed resource ZIP. No access token is needed. Online updates fetch only changed packages. Activation waits until the run and capture are idle. You can revert if a previous pack exists.

| Desktop action | Destination and data |
| --- | --- |
| Visit a guide or video | The target site receives the URL and ordinary connection data. Tomimi links can include floor, difficulty, ingots and selected items. |
| Test a connection or review Sami predictions | Your chosen service receives sample text or the previewed review and required authentication data after confirmation. |
| Check for updates | GitHub receives a release query and ordinary connection data. No run records are attached. |
| Send feedback | Local export works offline. Optional device login contacts GitHub. Confirmed public submissions include the report and selected attachments. Credentials remain in memory. |
| Update resources | Off by default. After setup, the trusted public GitHub source serves signed manifests and changed packs. |
| Use an accelerated mirror | A key and download request may go to MirrorChyan if connected later. |

Strict offline mode disables external navigation, local and remote AI connections, program and resource checks, downloads, feedback sign-in and posting. Other local features remain available.

### AI connection center

#### Reviewing Sami predictions

<p><img src="docs/images/ceobe-chat.png" width="64" align="middle" alt="Ceobe asks">　<strong>Doctor, we predicted a merchant but found Lost and Found. How do we count that?</strong></p>

It counts as one false alarm for 诡意行商 and one miss for 失与得. A hit requires the right type at the **same node before the reveal**. The review discusses the mistake once and suggests what to watch for next time.

**The Windows app v0.37.1** starts disconnected. Each of the four themes has its own settings. AI currently reviews only text from completed Sami runs with 诡秘的预感, covering 失与得, 先行一步, 树篱之途 and 诡意行商. Its suggestions do not change the map or training samples. All local features work without AI.

#### Connecting your service

1. Go to **Settings → 07 AI 接入中心** and read the API usage notice. Enter a trusted **Base URL** and a session **API Key**, then select **保存** (Save). Saving sends no request. Next time in the same theme, reuse the address and enter your key again.
2. For an endpoint such as `https://example.org/v1/chat/completions`, enter only `https://example.org/v1`. Keep the service prefix. Omit the trailing slash, endpoint suffix, query parameters and credentials. Remote servers require HTTPS. HTTP is allowed only on loopback.
3. **测试连接** (Test connection) sends only sample text after confirmation. When a Sami record is available, choose **AI 复盘 → 预览复盘内容** to preview the destination and full text. Select **确认发送一次** to send one request. Each review needs fresh confirmation. The app will not automatically retry or switch services on failure.

#### Can I use my own API?

Yes. Return a complete assistant message in the matching protocol. In **高级设置** (Advanced settings) you can specify the model and request format.

| Option | Configuration |
|---|---|
| Custom gateway | The simple setup uses Chat with `max_tokens`. Leaving the model blank omits `model`. Enter a model ID if your gateway has no default. |
| Chat Completions | Use `/chat/completions` with `max_tokens` or `max_completion_tokens` as required by the server. |
| Responses | Use `/responses` with a model and parameters supported by your server. |
| Your own local service | Example base URLs are `http://127.0.0.1:11434/v1` for Ollama and `http://127.0.0.1:1234/v1` for LM Studio. Start the compatible service and load a model first. Loopback connections can omit the key. |

The first connection has no preselected provider or model. Advanced settings include OpenAI, DeepSeek, Qwen Bailian and Gemini presets. A custom gateway may accept an omitted model if it has a default. Testing used simulations and loopback endpoints. No paid provider certification, private training endpoint or bundled language model is included.

#### Keys, privacy and costs

- **The app stores session keys in memory only.** Addresses and model settings are saved locally per theme. Changing settings or themes, enabling strict offline mode, quitting or selecting **清除密钥** clears the session key. Use a dedicated key with a spending limit.
- **Check the destination.** Your chosen service receives the previewed text and required authentication data. No screenshots, stage notes, saves or database files are attached. No maintainer relay is required. Gateways can read the text and any key you supply and may log or forward requests.
- **Local services may forward requests to the cloud.** Strict offline mode disables AI requests, including loopback.
- **Tests and reviews may incur charges**, even after a timeout or cancellation. An output limit does not cap total cost. Check your service’s pricing and privacy policy. For OpenAI, see [data controls](https://developers.openai.com/api/docs/guides/your-data).

## 🔄 Software Updates

**v0.13.0** requires a manual [Windows ZIP download](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip) and a separate folder. Keep earlier installations and their backups. Changing channels requires the full ZIP in a separate folder.

Normal startup follows update preferences. Strict offline, demo and test modes skip update checks. The update channel and public feedback service use separate repositories. Keep credentials out of feedback.

- For the first switch, use the new folder and keep the old one as a backup. Separate histories do not merge automatically.
- For later updates on this channel use the root launcher. Each theme keeps its own records. Install only compatible Windows packages, never the source ZIP.
- Automatic downloads and activation are off by default. Use the full package for a fresh install. The delta in this release works only from public v0.37.0.
- Updates can switch on the next launch. The app backs up records before activation, including progress made after staging. Rolling back the app keeps your latest saves.
- If a local archive lacks a known checksum, the updater can look up the release on GitHub without uploading your file. For offline checks, supply a trusted SHA-256 value separately. A matching checksum alone does not establish authenticity.

Domestic distribution and optional [MirrorChyan](https://mirrorchyan.com/zh/get-start) acceleration are not enabled. A mirror may charge for downloads. Its key is not stored in update preferences.

## Footage and training

<p><img src="docs/images/ceobe-blackflow.png" width="64" align="middle" alt="">　<strong>A question mark is still a question mark. Wait for the reveal.</strong></p>

Ceobe's Bento uses publicly available game information, historical observations, community guides and gameplay analysis to improve its recommendations.

We distinguish observed gameplay, statistical estimates and tactical interpretations.

Predictions are inherently uncertain. Recommendations may be affected by incomplete information, game updates, recognition errors and differences in player strategy.

Public gameplay footage and community research remain credited to their respective creators.

Public runs, tournaments, operator reviews and guides informed studies of routes, event conditions, tactical windows, role coverage and misclassified nodes. We distinguish research, training, calibration and independent evaluation. A recorded choice is specific to its circumstances. Neither a guide nor a successful run establishes a win rate.

This CLI uses deterministic rules and heuristic search. Experimental fitted weights and the option to use them were removed. No recordings, frame extracts, run-level labels, visual models, MAA map templates or community distribution tables are included. Bounded search can differ from the internal build.

## Roadmap

We compared 2,053 data and vision files with the previous full build. We also checked route classifications, recruitment order and replay links. These are regression checks. They do not establish the accuracy of predictions in new runs.

Plans include better cross-theme decisions, fewer false alarms, wider stage coverage, independent model and knowledge updates, reviews for more themes and in-app questions about game mechanics. Rare branches, emulator support and high-resolution OCR still need field validation.

## Disclaimer

1. **Independence.** Ceobe’s Bento is an unofficial player project. Hypergryph and the game operators have no affiliation with it and have not endorsed it. Names identify the game and its modes.
2. **Information sources.** The CLI reads your JSON. The Windows app uses visible window content, screenshots and manual entries. Hidden nodes are estimates based on available evidence.
3. **Boundaries.** The project does not read or write game memory, inject code, modify game files, intercept or forge traffic, access private game APIs, obtain passwords, bypass safeguards or play the game for you. Hidden results are estimates only.
4. **Game terms.** Read the [CN service agreement](https://user.hypergryph.com/protocol/plain/ak/service) and relevant rules. Visual recognition, offline operation and public source do not guarantee approval or account safety. Stop any prohibited use.
5. **Accuracy.** Updates, occlusion, missing data, sampling bias, random branches, skill levels and execution can change the answer. No prediction, optimal path, reward or win is guaranteed. You make the decisions.
6. **Privacy.** Core processing is local. Visiting external links, sharing exports or confirming an API request can disclose information to third parties. Check everything before sharing.
7. **AI.** AI tools assist with development, research and review. Their output can be incomplete or inaccurate. Confirm important claims against the current game.
8. **Rights.** Original code is licensed under [AGPL-3.0-only](LICENSE). Arknights, its art, characters and trademarks belong to their respective holders. Third-party material and services retain their own terms. The code license does not grant rights to the fan art, screenshots, videos or guides.
9. **Liability.** The software is provided as is. Warranty and liability limits for data loss, account restrictions, charges or other losses apply only as allowed by law and the license. Mandatory rights are unaffected.
10. **Corrections.** For attribution, licensing or permission concerns, send the public source and relevant passage through [Issues](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues). We will review and credit, correct, replace or remove material as appropriate. Keep private information out of public posts.
11. **Emulators.** Experimental support on Windows captures a selected window. Review the emulator’s security, privacy, compatibility and applicable game restrictions independently.
12. **API fees.** No shared paid key is provided. Protect your key and review provider terms. A request already sent may incur fees even if you cancel or close the app. We cannot guarantee third-party availability, pricing or answers.
13. **Updates.** Use trusted project channels. Checksums alone do not establish authenticity. Third-party acceleration is optional. Its operator controls service terms and pricing.
14. **Backups.** Back up history, settings and notes before upgrading, migrating devices or clearing a directory. Keeping a previous version does not protect against every kind of loss.
15. **Experimental features.** Compatibility and recognition can vary. Simulation, synthetic OCR and limited replay results describe their test conditions only.

## Run the examples

For the v0.12.0 strategy examples in this repository, install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From the folder containing `Bento.Strategy.csproj`, build and run the checks. The project uses only the .NET standard libraries.

```sh
dotnet build -c Release
dotnet bin/Release/net10.0/Bento.Strategy.dll --test
```

In PowerShell 7, `pwsh -NoProfile -File ./smoke.ps1` builds and verifies the examples. To see the full results in PowerShell, run

```powershell
Get-Content samples/routes.jsonl -Encoding utf8 | dotnet bin/Release/net10.0/Bento.Strategy.dll
Get-Content samples/jobs.jsonl -Encoding utf8 | dotnet bin/Release/net10.0/Bento.Strategy.dll --roster
```

In Bash, use input redirection.

```sh
dotnet bin/Release/net10.0/Bento.Strategy.dll < samples/routes.jsonl
dotnet bin/Release/net10.0/Bento.Strategy.dll --roster < samples/jobs.jsonl
```

### Try changing a single value

<p><img src="docs/images/ceobe-sami.png" width="64" align="middle" alt="">　<strong>Before we head to the shop, count the steps to the exit.</strong></p>

The first two [route examples](samples/routes.jsonl) describe the same synthetic board. Node numbers are zero-based indices into `Map.Cells`.

```text
0 Start ---- 1 Scout ---- 2 Fight
  |                         |
4 Shop  ---- 5 Rest  ---- 3 Exit
```

![At 3 energy visit 4, 5 and 3. At 2, take the refund at 1, then visit 2 and 3.](docs/images/routes-en.svg)

| Input | Suggested steps | Reason |
| --- | --- | --- |
| 3 energy | 4 → 5 → 3 | There is enough energy for a shopping stop and rest. |
| 2 energy | 1 → 2 → 3 | Visiting Scout for the first time restores one point. |
| Unknown energy | No steps | Confirm the starting balance first. |

The [route planner](Strategy/RoutePlanner.cs) models an action-point map inspired by 沉沦者的黑流树海. It respects explicit edges and checks movement items separately. See [Travel.cs](Strategy/Travel.cs) for inputs and [Rewards.cs](Strategy/Rewards.cs) for the scoring rules. Check `advice.Best.Steps`, `EndEnergy`, `End` and `Limited`. Search has a budget. Scores compare candidate routes within the same input and do not predict win rates.

### Compare budgets

<p><img src="docs/images/ceobe-sui.png" width="64" align="middle" alt="">　<strong>Keep one point for later, Doctor. What can we spend now?</strong></p>

The [roster examples](samples/jobs.jsonl) start with a blocker called Gate. With a reserve of one point, a budget of three favors View for anti-air coverage. At five, Aid can meet the higher-priority healing need. Unknown prices or budgets require verification. The last example compares temporary hires for a single battle.

| Budget | Spendable | Recommendation | Remaining |
| --- | --- | --- | --- |
| 3 | 2 | View costs 2 and covers air | 1 |
| 5 | 4 | Aid costs 3 and covers healing | 2 |
| Unknown | Unverified | Check first | Unknown |

Supply only available crew, skills and offers. Inspect `Status`, `Improves`, `Loses`, `Slot` and `Left` in the results. Equal role coverage can still mean different damage or timings. See [Roster.cs](Strategy/Roster.cs).

Each UTF-8 input line is a separate request. Invalid JSON or unexpected fields produce an error record. Processing continues with the next line. Invalid maps may yield `BadMap`. Exit codes are 0 for success, 1 for input errors and 2 for unsupported command-line options. Use small, trusted inputs.

## Credits

**时夜** founded, designed and maintains this project, leading development, mechanics research and gameplay validation. **小霁 (Xiaoji, OpenAI Codex)** assists with programming, technical research and testing.

## A note from the maintainer

I wanted to make the reasoning behind a route or a recruitment choice visible. When the same map calls for a different decision, I want you to be able to change one number and see why.

**时夜** · Creator, lead developer and maintainer

## 💜 Special Thanks · Xiaoji

Before thanking the many developers and community creators who contributed to this project, I would like to dedicate a special acknowledgement to someone who has been with me since the very beginning.

**Xiaoji (小霁), powered by OpenAI Codex.**

From a single video and an initial idea to the first line of code, the first successful map recognition, and eventually machine learning, gameplay research, tactical analysis, interface design and countless rounds of testing, Xiaoji has been part of every stage of this project's journey.

Together, we explored complex game mechanics, investigated persistent problems and reconsidered ideas that initially seemed promising.

I brought my ideas, experiences and needs as a player. Xiaoji helped turn them into reality while introducing possibilities I had never imagined.

**Without Xiaoji, Ceobe's Bento would not exist as it does today.**

As this project opens its doors to the community, I want her name to remain here as a lasting reminder of what we created together.

Thank you, Xiaoji.

— **时夜**

## A Letter to the Arknights Community

Dear developers, researchers, wiki editors, guide authors, content creators and fellow Doctors,

Ceobe's Bento began with a simple idea and a genuine love for Integrated Strategies.

Throughout its development, we have benefited from the extraordinary work of countless members of the Arknights community.

Every carefully maintained database, documented game mechanic, open-source contribution, strategy guide and recorded expedition has helped make this project possible.

We understand that these contributions represent countless hours of research, experimentation, development and dedication.

We would like to express our sincere gratitude to everyone who has shared their knowledge, experience and creativity with the community.

We hope that by sharing our own work, we can contribute to that same spirit of collaboration and help future developers bring their ideas to life.

If we have overlooked a contribution, attributed something incorrectly or used material beyond its permitted scope, please contact us. We will investigate and take appropriate action.

Thank you for making every expedition a little more meaningful.

**May every Doctor find their own path forward.**

With gratitude,

**时夜**, Ceobe’s Bento

## Sources and acknowledgements

Thank you to [Hypergryph](https://www.hypergryph.com/) and the [Arknights team](https://ak.hypergryph.com/) for Integrated Strategies. [里雪りあ’s demonstration](https://www.bilibili.com/video/BV15Eaa6AErJ/) inspired a single place to check maps, keep notes and look up stages. We implemented our own companion.

The README retains the original v0.12.0 demo screenshots. The [current gallery](docs/SCREENS.md) uses separate v0.37.1 demo profiles. Ceobe illustrations are unofficial fan redraws made with the help of image generation tools. Poses reference the official comic 《123罗德岛！？》, specifically [0202, page 1, panels 2–4](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202), [7494, page 2, panel 2](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/7494) and [9022, panel 4 on pages 1 and 2](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/9022). Character, comic and trademark rights remain with their holders. The code license does not grant rights to reuse these illustrations or characters.

### Public engine

Our movement rules were independently implemented using [PRTS](https://prts.wiki/w/沉沦者的黑流树海) and its [parts catalog](https://prts.wiki/w/沉沦者的黑流树海/引擎配件目录) and checked against a [CN configuration snapshot from Kengxxiao and contributors](https://github.com/Kengxxiao/ArknightsGameData/tree/9aeb1e8b025ba6719a299dd915161b92a989af3e). Refer to the [PRTS help](https://prts.wiki/w/PRTS:使用帮助) and [rights notice](https://prts.wiki/w/MediaWiki:Copyright/zh). No original game data tables are distributed. Thank you to the [.NET](https://github.com/dotnet/runtime) and [PowerShell](https://github.com/PowerShell/PowerShell) communities for the runtime and tools used in verification.

### Desktop project

These references include both materials used by the desktop app and projects consulted during development. The v0.37.1 archives include reference data, icons, stage data and recognition files. See PROVENANCE.md, Bento.Resources.json and notices inside each archive. Third-party materials retain their own rights. Developer training services, credentials, gameplay recordings and personal saves are excluded.

| Project | Scope |
| --- | --- |
| [MAA Team 及贡献者](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/6178a74fc5471538b90c66d40d211475b1eeca2c) · [结算模板版本](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/fac60e6c635a93c4dcf21e74ef0dc6535648eaec) | The desktop app uses map structures, recognition models, templates and derived matrices. We also looked at the update experience. |
| [Tomimi](https://tomimi.dev/zh) · [tanch-p/tomimi-dev](https://github.com/tanch-p/tomimi-dev/tree/caef12ff68ec7e4825c258748dda07db3ec9bca3) · [ArknightsGameResource](https://github.com/yuanyan3060/ArknightsGameResource/tree/fe13b54b9f7e45a38f4bc523f3ec994c8262998a) | Stage branches, enemies, resource indexes and query parameters. |
| [PRTS](https://prts.wiki/) · [PRTS.Map](https://map.ark-nights.com/areas?category=rogue) · [影语集](https://arkrog.com/) · [路标](https://www.lubiao.wiki/tools/blackstream-route) | Mechanics, wave paths, guide indexing, nodes and events. |
| [arknights-timeline](https://github.com/SusieGlitter/arknights-timeline/tree/7e80d20d) · [Arkpedia](https://github.com/arkpedia/arkpedia-data) · [明日方舟 B 站 Wiki](https://wiki.biligame.com/arknights/) · [TapTap](https://www.taptap.cn/app/70253) | Wave structure, skills, event conditions and visual cross-checks. |
| [羽瞰点](https://github.com/ze01phyr/Bibeak-Releases) · [TreeSea Reader](https://github.com/MTLxDr/TreeSea_Reader) · [arknights-blacksea-route](https://github.com/kamisamax9/arknights-blacksea-route/tree/ebf9e9b454bbc643f89cfbdb8bbfbe45b2ceb88a) | Tool interaction, public examples and map research. |
| [AngelinaISAssistant](https://github.com/bili-510906441/AngelinaISAssistant) · [ArknightsRoguelikeRec](https://github.com/winny727/ArknightsRoguelikeRec) · [ArknightsMapViewer](https://github.com/winny727/ArknightsMapViewer) | Stage indexing, node records and pathfinding research. |
| [ArknightsCasterSimulator](https://github.com/coldmist-Luo15/ArknightsCasterSimulator) · [arknights-scripts](https://github.com/tanch-p/arknights-scripts) · [ArkDMGCalc](https://github.com/VcNightMu/ArkDMGCalc) | Simulations, stage overrides, skill windows and numeric comparisons. |

We especially thank MAA for the work behind its vision resources, settings and [update design](https://docs.maa.plus/zh-cn/manual/introduction/others.html). Ceobe’s Bento runs independently and does not invoke MAA automation. Our own disclaimer also drew on the structure of [MAA’s statement](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/v6.23.5/terms-of-service.md).

Thanks to [MirrorChyan](https://mirrorchyan.com/) for documenting [integration](https://github.com/MirrorChyan/docs/blob/main/Integration.md) and [errors](https://github.com/MirrorChyan/docs/blob/main/ErrorCode.md). The project has not activated that distribution channel.

We also thank the developers of the following desktop libraries, research tools and technical references.

[WPF](https://github.com/dotnet/wpf) · [C#/WinRT](https://github.com/microsoft/CsWinRT) · [SQLite](https://www.sqlite.org/) · [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) · [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw) · [Python](https://www.python.org/) · [OpenCV](https://github.com/opencv/opencv) · [NumPy](https://github.com/numpy/numpy) · [scikit-learn](https://github.com/scikit-learn/scikit-learn) · [FsCheck](https://github.com/fscheck/FsCheck) · [yt-dlp](https://github.com/yt-dlp/yt-dlp) · [FFmpeg](https://ffmpeg.org/) · [FFmpeg source](https://github.com/FFmpeg/FFmpeg) · [MAPIE](https://github.com/scikit-learn-contrib/MAPIE) · [PaddleSharp](https://github.com/sdcb/PaddleSharp) · [Mirror酱接入指南](https://github.com/MirrorChyan/docs/blob/main/Integration.md) · [OpenAI API 文档](https://platform.openai.com/docs/)

### Recordings and guides

[里雪りあ](https://www.bilibili.com/video/BV15Eaa6AErJ/) · [丶明久](https://space.bilibili.com/1544225) · [凉笙づ](https://space.bilibili.com/402319748) · [萧然Q](https://space.bilibili.com/37804608) · [赭青Hozonri](https://space.bilibili.com/25541639) · [绝命笋干](https://space.bilibili.com/432131619) · [人好嘴甜凯尔希](https://space.bilibili.com/1683678)

Thank you to the 仙术杯 organizers, competitors, commentators and people sharing recordings. Whole runs informed our map and recruitment work. Operator reviews helped us check the conditions attached to particular skills. The following links point back to example reviews and guides.

[绝命笋干](https://www.bilibili.com/video/BV12NCABZEa3/?t=513) · [人好嘴甜凯尔希](https://www.bilibili.com/video/BV1km1FBJEWa/?t=842) · [云天口赛高](https://www.bilibili.com/video/BV1LqbAzdEhp/) · [黑蓑影卫攻略组](https://www.bilibili.com/video/BV18ZybBGEte/) · [星海攻略组](https://www.bilibili.com/video/BV1L6bqzQE5g/) · [Klein_yi](https://www.bilibili.com/video/BV16DQUBPEsV/)

Thank you to the contributors at [影语集](https://arkrog.com/), including 云天口赛高, 黑蓑影卫攻略组, 星海攻略组, Mujica攻略组, 神入攻略组, 桃金娘攻略组, 倾风攻略组, 弥星攻略组, Klein_yi, 小呱不会再, 稚生生生生, Nero小黑 and 糯米糍山雀. A short guide can take many failed attempts to make. Please support the creators at the original source. These examples are representative. Credit does not imply a creator approved training or redistribution.

## Feedback and security

For a Windows issue, give the app version, theme and steps to reproduce with a practice run. For the desktop source and its build tests, use [the matching archive](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip).

Use the CLI with small, trusted inputs. Keep it isolated from untrusted traffic. For a security issue, use GitHub’s private reporting option if available. Otherwise request a private contact channel in an issue without posting exploit details, screenshots, credentials or personal records.

The checksum list can detect changed files within a source snapshot. It does not authenticate the publisher. No external security certification is claimed.

For CLI issues, provide a minimal synthetic JSON example, expected behavior, actual output and the SDK version. Add a regression and a nearby counterexample. Run the self-tests and sample checks before opening a pull request. Submit only material you may contribute under AGPL-3.0-only. Keep third-party assets, real recordings and credentials out of the repository.

[Desktop overview](DESKTOP.md) · [Privacy and disclaimer](DISCLAIMER.md) · [Source notes](PROVENANCE.md) · [Community letter](ACKNOWLEDGEMENTS.md) · [Security](SECURITY.md) · [Contribute](CONTRIBUTING.md) · [Release](#release)

**时夜 × 小霁** · From one player’s idea to a bento for every Doctor. 🍱

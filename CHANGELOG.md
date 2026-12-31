# 版本记录 · Release notes

## v0.37.2

[GitHub Release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.2)

资源更新已接通。默认只检查，有新内容时点首页「查看更新」，再决定是否下载。进阶后能核对精二，招募和购买也会比较留资源的选择。新手指南第 45、56、71、72 页有示例。

**新增功能**

- 首页有新资源时会提示。点「查看更新」可核对内容，默认只检查。设置里已填好官方仓库和签名公钥指纹，游戏理解、视觉识别、抓位和藏品推荐等模型可以单独更新。

**体验改进**

- 本局已招的干员进阶后，若连续画面能对上，参谋可提示核实精二。确认只补阶段，保留原人数和希望。信息不全时先提示核对人选。
- 比较招募时会考虑缺口和预留后的希望。免费人选能补齐同样的稳定岗位时，可看付费人选还多了什么、能省多少希望。
- 比较藏品时会标出当前能受益的队员和还缺的搭配。整店试算会同时看买后的余额和下一家店的预留。

**问题修复**

- 修正了有些能立即帮到现有队员的商品没进入比较的问题。同价并列时明确任选一件，只算一件的钱。

**升级与存档**

- 从 v0.37.1 升级，请先备份便携目录，在「设置 → 08 版本更新」检查程序更新，按提示安装增量或完整包。这次先升级程序，以后才可单独更新模型。不要手动解压增量包。
- 完整包请解压到新文件夹，从中文启动器打开。先保留旧文件夹和存档，核实本局记录后再整理。

**已知限制**

- 首批资源清单与随包的 18 份模型一致。本次改进来自程序逻辑，未启用试验权重。模型变更需重启。画面遮挡、切换过快仍可能漏读，进阶、购买和费用请对照游戏确认。

### English

The official resource channel is connected. Review the home notice before downloading. You can also confirm promotions and compare hiring or buying against keeping your resources. See pages 45, 56 and 71–72 of the guide.

**New features**

- Home now indicates available resource updates. Select 查看更新 to review them. The official source and signing fingerprint are built in. By default the app only checks. Game knowledge, visual recognition, recruitment and collectible models can now be updated separately.

**Improvements**

- The advisor can ask you to verify an existing recruit’s promotion when consecutive screens match. Confirming updates only the elite stage. Headcount and Hope stay unchanged. If details are missing, check the candidate first.
- Recruitment comparisons consider missing roles and spendable Hope. When a free option covers the same reliable roles, compare the conditional benefits of spending against the Hope saved.
- Collectible comparisons distinguish current beneficiaries from potential combinations. Shelf comparisons show remaining funds and respect reserves for the next shop.

**Fixes**

- Useful items for the current squad could be omitted from comparisons. Tied alternatives at the same price now explicitly cost one item, whichever you choose.

**Upgrading and saves**

- Back up your v0.37.1 portable folder. Use Settings → 08 版本更新 to install the program delta or full package. Update the program first to enable separate model updates. Do not extract a delta manually.
- Extract the full package to a new folder and use the Chinese launcher. Keep the previous folder and saves until you have checked your run records.

**Known limitations**

- The initial manifest matches the 18 bundled models. This release updates client logic and keeps experimental weights disabled. Model changes require a restart. Check promotions, purchases and costs in game, especially after overlays or fast transitions.

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| [Ceobe-Bento-v0.37.2-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.2/Ceobe-Bento-v0.37.2-source.zip) | 139,949,678 | `2b55b27331c6c45b173c9a5f1e2ca4eb2a1ceb67d7c28cc7071f7630716e4d1a` |
| [Ceobe-Bento-v0.37.2-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.2/Ceobe-Bento-v0.37.2-win-x64.zip) | 265,083,813 | `f9de640ad1010a14ac0544aed600e9003a6266b5d71c4abb898598481525d1b6` |
| [Ceobe-Bento-v0.37.1-to-v0.37.2-win-x64.delta.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.2/Ceobe-Bento-v0.37.1-to-v0.37.2-win-x64.delta.zip) | 25,179,714 | `cb2a797629e9c8e708eb5af7a04f18148275eb7f505cbdd60f6fbf017f37023b` |

## v0.37.1

[GitHub Release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1)

黑流树海招募券翻页后，可以保留原名单，再补进下一屏的人。打开「本局参谋 → 招募」，先核对名字、等级和实价。新手指南第 41、42 页有主窗和 Tab 示例，第 61 页可查四主题的预算与路线提醒。

**新增功能**

- 黑流普通券可用「核对补人」保留已填名单。想单独核对临招、进阶或缺的等级，点「逐个核」。确认补入只改变比较栏。

**体验改进**

- 黑流券面可以多核对一批原先漏掉的人名和数字等级。疑似免费会提醒核价，符合条件时可对照能补同一缺口的免费人选。等级本身不改排名。
- 界园兑换时会核对票数和预留，纵移可达但收益偏低时会提醒。萨卡兹分支太多时提示先查第一步。

**问题修复**

- 黑流黄商店修改刷新费后，单件和整店按本页费用重算。萨米购买「安玛的爱」时，可以一起核算重构和其他商品的花费。
- 比较藏品和购物时，区分多带几人和能否同时多部署一人。名单或券面变化后，过期的补人确认不能再写回旧选择。

**升级与存档**

- 从 v0.37.0 升级时请先备份便携目录，在「设置 → 08 版本更新」里选择增量或完整包。更新后仍从原目录的中文启动器进入。请勿手工覆盖解压增量包。
- 完整包请解压到新文件夹，从中文启动器打开。先保留旧文件夹和存档，核实本局记录后再整理。

**已知限制**

- 窄卡、遮挡和翻页仍可能漏人。读到等级不代表已核实精英阶段、技能或模组。仍沿用上版 18 份模型文件，本次改动没有替换抓位或藏品模型。

### English

On a Blackflow Forest recruitment voucher, keep the first page and add candidates from the next. Check names, levels and actual costs under 本局参谋 → 招募. See pages 41–42 of the Chinese guide for the main window and Tab, and page 61 for budget and route checks.

**New features**

- On a standard Blackflow voucher, use 核对补人 to extend your list or 逐个核 to check temporary recruits, promotions and missing levels individually. Confirmation only changes the comparison.

**Improvements**

- More names and numeric levels can be reviewed in Blackflow. Verify suspected zero prices. When eligible, a free alternative can be compared for the same role. Level alone does not change the ranking.
- Sui exchanges check tokens and reserves. The planner flags reachable but low-value vertical moves in Sui and warns when there are too many branches to compare every route in Sarkaz.

**Fixes**

- Changing the refresh fee in a Blackflow parts shop now updates item and basket comparisons together. In Sami, check reconstruction costs alongside other purchases when considering 安玛的爱.
- Shop and collectible comparisons distinguish squad size from simultaneous deployment capacity. After an edit or a voucher change, stale confirmation controls cannot restore an older selection.

**Upgrading and saves**

- From v0.37.0, back up the portable folder and use Settings → 08 版本更新 to apply the delta or full package. Reopen the Chinese launcher in the same folder. Never extract a delta manually.
- Extract the full package to a new folder and use the Chinese launcher. Keep the previous folder and saves until you have checked your run records.

**Known limitations**

- Narrow cards, overlays and scrolling can still hide names. A level does not confirm promotion, skills or modules. All 18 model files from v0.37.0 are retained, including recruitment and collectible ranking.

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| [Ceobe-Bento-v0.37.1-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip) | 139,542,797 | `3798fd238a77b0b76dbe8eea970edfe17bddf93be607acf811c6e987b9baf157` |
| [Ceobe-Bento-v0.37.1-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip) | 264,668,804 | `491356b320e0576e8ec298caa598bc9a4e9c86b2d388ac75490bb4d81ef135c2` |
| [Ceobe-Bento-v0.37.0-to-v0.37.1-win-x64.delta.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.0-to-v0.37.1-win-x64.delta.zip) | 24,684,777 | `bc65fe564aa209acb9116cf62e500ef3cb427ffe334fe1f7a3bca3fde5c4a9db` |

## v0.37.0

[GitHub Release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.0)

四个主题都可以边拖地图边看合图。黑流树海补充了「旧日重燃」的战前准备和零件试算，界园可以按格记下树洞里的选择。新手指南第 19 页有常用操作入口。

**新增功能**

- 开启自动读取后，按住游戏地图空白处慢拖，让相邻两屏重叠一列。按 Tab 可查看合图和查路线。只读片段和上次合图会单独标出，合图不代表整层都已扫完。
- 界园新增树洞手记。按本局、境和格位分别记录拾遗、易与、祸乱。易与可以先读货架再核实票数和生命价，刷新后另记一页。是否已经买到由你勾选。
- 黑流树海可按当前格和行动力比较树洞、狭路、据点等目标。首层会区分构型提示与已揭示的商店。打开「结局」可按「旧日重燃」核对信物、灰坑开局和连打准备。
- 黑流零件箱能试算先卖后买、刷新和丢弃。比较黄商店报价时会为下一步留钱，并按换件后的空间、剩余次数和可达目标核对收益。试算不会改动背包。

**体验改进**

- 四个主题都能在拖图时继续核对顶栏。希望、源石锭等读数分别确认，数字冲突或过期时会暂停使用，缺少的数值可在本局设置手填。
- 萨卡兹在部分宽屏和带边框画面里能多读到一些边列与行商详情。拖到只剩一列时，可回看先前接好的路。遇到收费标记，先看清游戏确认框。
- 战前可以先查关键波次，再按能出战的人、首放费用和对空缺口比较补位。黑流通常追猎前会提示希望该留多少，尚未升级时先按当前余额计划。
- 查藏品时可以从主力干员反查适合的物品，也可以看队里谁能受益。涉及交还或限次触发时，建议会区分已经持有、即将交出和条件还没满足的效果。
- 新手指南从 38 页扩充到 69 页。第 2 页按问题查找，第 19 页按本局要做的事查找。新增慢拖补图、树洞手记、冲突核对、零件试算等示例。

**问题修复**

- 调整窗口大小或切回游戏后，上一次读到的内容有时会晚到。小刻会检查新画面是否仍来自当前窗口，失效的结果会被丢弃。若画面没有更新，停稳后按 F5。
- 以前选中两个点查不到路，方向受限也可能被提示补扫。现在先看左侧所选两格的结果。只能反向走时可对调起终点，缺了中间一段才需要回拖。
- 窄屏滑动时可能漏掉卡片姓名，结果页与已选姓名冲突时还可能误把重复读取当作确认。现在会补核完整卡片，冲突时保留「到达记录待核」，请按实际结果和编队核对。
- 切换商店、出售或刷新时，旧货架上的价格可能仍在参与比较。现在会等待当前货架和金额稳定。红价、估价和仅供核对的价格不会直接进入购买建议。
- 萨卡兹长背包翻页后，之前的勾选可能仍被沿用。现在会区分当前页和已看过的物品。改动选择或换了画面后要重新核对，即使勾选件数相同也一样。
- 确认页和移动面板有时会露出背后的物品名或旧地图。小刻会暂停受影响的提示，回到清晰画面再读。核对实际到账后再用这笔钱安排下一步。
- 战后画面上的关名有时会被当作新关，展开详情时手动读取又可能记下受遮挡的地图。小刻会避开已识别的结算提示，查路线请先收起详情。

**升级与存档**

- 从 v0.36.1 升级时请先备份便携目录，在「设置 → 08 版本更新」里选择增量或完整包。更新后仍从原目录的中文启动器进入。请勿手工覆盖解压增量包。
- 完整包请解压到新文件夹，从中文启动器打开。先保留旧文件夹和存档，核实本局记录后再整理。

**已知限制**

- 慢拖时请给相邻两屏留出重叠。低帧率、窗口过小或文字遮挡仍可能漏读节点、标价和姓名。合图只表示已扫到的区域，旧快照和试算都须按实际游戏画面核实。
- 实战核对使用了开发录像，本次未做新作者整局独立验证。推荐仅供参考，购买、招募和路线请以游戏内的实际信息为准。

### English

Review joined maps while panning in all four themes. Blackflow Forest adds preparation for the fourth ending and parts comparisons. In Sui, save tree hollow notes by cell. Page 19 of the Chinese guide links to common tasks.

**New features**

- With automatic reading on, drag an empty area of the game map slowly. Leave a column of overlap. Press Tab to review the joined map and check paths. Read-only fragments and previous maps are marked separately. A joined view may still be incomplete.
- Open the new tree hollow journal on the Sui map. Keep notes by run, region and cell. For trade shelves, check ticket counts and life costs before saving. Save a refreshed shelf separately and mark purchases yourself.
- In Blackflow Forest, compare goals such as tree hollows and outposts using your current location and action points. First-floor layout clues are distinguished from revealed shops. Use the endings screen to check tokens, opening deployments and back-to-back fights for the fourth ending.
- In the Blackflow parts box, preview selling before buying, refreshing and discarding. Shop comparisons set funds aside for the next step and use the space, charges and reachable goals after the exchange. Previews leave your inventory unchanged.

**Improvements**

- In all four themes the app keeps checking the resource bar as you pan. Hope, ingots and other readings are confirmed separately. Conflicting or expired values are put on hold. Fill in missing values in the run settings.
- Sarkaz maps can recover more edge columns and merchant details in some wide or bordered views. When only one column is visible, review the earlier joined view. Check the in-game confirmation before paying for a move.
- Review key waves and compare potential recruits against the available lineup, opening costs and anti-air coverage. Before a normal hunt in Blackflow Forest, check how much Hope to reserve. Plan with the current balance until a level-up is confirmed.
- Look up relics for a key operator or check who benefits from an item. For returns and limited uses, the comparison distinguishes effects you have, effects you would lose and conditions you have yet to meet.
- The Chinese beginner’s guide now has 69 pages, up from 38. Find a problem on page 2 or a run task on page 19. New examples cover joining maps, tree hollow notes, conflicting reads and parts comparisons.

**Fixes**

- Resizing the game or switching back could leave a late result on screen. The app checks the window again and discards stale results. If the view has not updated, let it settle and press F5.
- A one-way path could trigger an unnecessary rescan prompt. Check the result for the two selected cells on the left. Reverse the endpoints for a one-way link. Pan back to scan a gap only when a section is missing.
- Narrow cards could lose names while scrolling, and repeated reads could clear a conflict between the selection and the result. The app rechecks full cards and keeps conflicting arrivals pending until you verify the result and roster.
- Old prices could affect a comparison after switching shops, selling or refreshing. The app waits for the current shelf and balance to settle. Red, estimated and review-only prices stay out of purchase recommendations.
- Selections could carry over after paging through a long Sarkaz inventory. The app separates the current page from previously seen items. Recheck after a selection or snapshot changes, even when the number selected stays the same.
- Item names or an old map could show through a confirmation or movement panel. Affected prompts are paused until the view is clear. Check what was actually received before planning the next purchase.
- The previous stage title could be read as a new stage, and a manual read could save part of the map behind a stage panel. Recognized result banners are now filtered. Close the stage panel before checking a route.

**Upgrading and saves**

- From v0.36.1, back up the portable folder and use Settings → 08 版本更新 to apply the delta or full package. Reopen the Chinese launcher in the same folder. Never extract a delta manually.
- Extract the full package to a new folder and use the Chinese launcher. Keep the previous folder and saves until you have checked your run records.

**Known limitations**

- Keep an overlapping column between views. Low frame rates, small windows and overlays can obscure nodes, prices and names. Joined maps cover only scanned areas. Verify snapshots and estimates against the game.
- Gameplay checks used development footage. No full run by a previously unseen creator was independently assessed for this release. Verify purchases, recruits and routes in the game.

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| [Ceobe-Bento-v0.37.0-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.0/Ceobe-Bento-v0.37.0-source.zip) | 138,712,528 | `330a170540d9fd06a5f40a0f032568e076f987d71b764dced0fb848e50d528f1` |
| [Ceobe-Bento-v0.37.0-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.0/Ceobe-Bento-v0.37.0-win-x64.zip) | 263,788,131 | `71b82645c70f6c1a323a79e01a9e4ebb293d083828b99b097e27f5167a106cec` |
| [Ceobe-Bento-v0.36.1-to-v0.37.0-win-x64.delta.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.0/Ceobe-Bento-v0.36.1-to-v0.37.0-win-x64.delta.zip) | 23,941,103 | `73efc2de57ec22982d257af6f65e7821f3dfdcfcd5d177a0069c7567b9f98f35` |

## v0.36.1

[GitHub Release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.36.1)

这次更新了 38 页《新手入门指南》。第一次用，从第 1 页开始。遇到问题，翻到第 2 页点选你的情况。地图拖不全看第 19 页，升级后找不到记录看第 35 页。软件免费，请认准 Rhitta122/Ceobe-Bento-Public。

**新增功能**

- 指南第 2 页新增 24 个常见问题入口。点击问题跳到对应步骤，或用 38 个书签直接翻页。

**体验改进**

- 第 16 至 24 页按实际操作讲解 Tab、黑屏、黄框、慢拖整层地图、查路和升级后的希望试算。第 33 至 38 页讲备份、升级、找回记录和核对反馈回执。

**问题修复**

- 旧指南从已有压缩包讲起，第一次下载容易选错文件或误开 Tide.exe。现在从找到 Windows 完整包开始，一步步讲解完整解压、打开中文启动器和排查启动提示。

**升级与存档**

- 使用公开版 v0.36.0 时，先备份便携目录，再到「设置 → 08 版本更新」选择配套增量或完整包。继续从原根目录的「小刻的肉鸽便当.exe」启动，保留四主题档案。请勿手动解压增量。
- 首次使用请下载 Windows 完整包并解压到可写目录。只想看教程，可从仓库首页直接下载 PDF。

**已知限制**

- 本版只修订教程和说明。图解取自 v0.36.0，保留示例版本号。地图、识图、策略、18 份模型权重和存档格式均沿用 v0.36.0。

### English

This release expands the Chinese beginner’s guide to 38 pages. Start on page 1 or pick a problem on page 2. For a long map see page 19. For missing records after an update see page 35. The app is free. Download it from Rhitta122/Ceobe-Bento-Public.

**New features**

- Page 2 has 24 shortcuts for common issues. Choose a question or use one of the 38 bookmarks to go straight to a step.

**Improvements**

- Pages 16–24 cover Tab, black screens, the capture border, panning across a floor, tracing a path and checking hope after a level-up. Pages 33–38 cover backups, upgrades, finding saves and checking feedback receipts.

**Fixes**

- The old guide assumed you already had the ZIP. It now shows which Windows download to choose, how to extract everything and how to use 小刻的肉鸽便当.exe if you opened Tide.exe by mistake.

**Upgrading and saves**

- From public v0.36.0, back up the portable folder and choose the matching delta or full ZIP under Settings → 08 版本更新. Keep using 小刻的肉鸽便当.exe in the original root to retain your four profiles. Do not extract the delta yourself.
- New users should extract the full Windows ZIP to a writable folder. To read just the guide, download the PDF from the repository home page.

**Known limitations**

- This is a documentation update. The screenshots retain their original v0.36.0 labels. Maps, recognition, strategy, all 18 model weight files and the save format are unchanged.

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| [Ceobe-Bento-v0.36.1-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.1-source.zip) | 130,626,816 | `ba2cc893bc5393abfa9fa3ebdac1190706079281e38cb727fd5db9eceec308b6` |
| [Ceobe-Bento-v0.36.1-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.1-win-x64.zip) | 255,361,761 | `6066d47e621ff00a87ea868a40d44098d8aeed96e13bcc08b0862384da72c9a8` |
| [Ceobe-Bento-v0.36.0-to-v0.36.1-win-x64.delta.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.0-to-v0.36.1-win-x64.delta.zip) | 15,468,342 | `1a960a185219fe521902a5a6a1ac59060cef6fd5a074b04d85c478b3d4a1e3ce` |

## v0.36.0

[GitHub Release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.36.0)

地图太长时，先在一端停稳，再慢慢拖过整层，最后停一下。打开「地图 → 地图回看 → 整层路线」，点起点和终点就能查已见道路。萨米还能在合图上规划。小刻免费开源，下载请认准 Rhitta122/Ceobe-Bento-Public。

**新增功能**

- 四个主题的地图回看都能查整层路线。依次选起点和终点，查看沿已读连线能走到哪里。萨米可在主地图的「本层合图」与「原视野」间切换，再选「规划路线」核对抗干扰消耗。
- 地图和 Tab 浮栏新增「升级希望」。本局参谋的招募页可比较普通作战、紧急作战后能否付得起下一张券，区分现在可花、必须预留和胜利后可能得到的希望。
- 关闭主窗口时可以选最小化到任务栏、取消或退出。完整包根目录新增第一次使用说明和 20 页图文指南。

**体验改进**

- 拖动地图时加快采样。相邻视野能唯一对齐时，跨三屏及以上也可继续拼接。模糊、遮挡或分区不连通时保留可核实的局部，未见道路不补画。
- 中文启动器遇到缺件时先提示完整解压，并提供重新检测。完整 Windows 包仍自带运行环境。

**问题修复**

- 萨米慢拖时，整层地图有时会被拆成两三张。现在会保留连续视野，中途停在裁切画面导致孤点时，仅在同层地标、位置和已见连线一致时恢复先前看清的路。
- 黑流树海顶边节点、打开详情后的局部和部分直播布局更容易读到。修复遮挡时跨区误接的情况，回看在窄窗仍保留九个跳转位置。

**升级与存档**

- 从公开版 v0.35.2 升级，请先备份便携目录，在「设置 → 08 版本更新」选择对应增量或完整包，再用原根目录的中文启动器打开。保留四主题档案，不要自行解压增量包。
- 新安装请完整解压到可写目录，先看「00-第一次使用请先看.txt」。从其他渠道迁入请保留旧目录，独立目录不会自动合并记录。

**已知限制**

- 本版沿用第 131 轮已验收的策略和 18 份模型权重，更新两份地图识别脚本。开发录像回放、历史坐标和离屏测试不能代表所有实战环境。未验证真实游戏中的实体 Tab。
- 局部回看只展示已见信息，无法确认的节点可能留空。路线连通不保证行动力或其他资源足够。萨米五、六层紧急作战的基础经验 36 为估算，请以实际结算为准。

### English

For a long floor, pause at one end, pan slowly across it and pause again. In 地图 → 地图回看 → 整层路线, select two nodes to trace observed paths. Sami also supports planning on a joined map. Ceobe’s Bento is free. Download from Rhitta122/Ceobe-Bento-Public.

**New features**

- All four map histories can trace observed routes across a floor. Pick a start and an end. In Sami, switch between 本层合图 and 原视野 on the main map, then open 规划路线 to check Anti-Interference costs.
- Check experience and potential Hope gains from the map or the Tab bar. In the recruitment adviser, compare regular and emergency battles against the next voucher. The preview separates spendable Hope, reserves and possible gains after a win.
- Choose minimize, cancel or quit when closing the main window. The complete ZIP now includes first-use instructions and a 20-page illustrated guide.

**Improvements**

- Map sampling speeds up during panning. Successive views can join across three or more screens when they align uniquely. Partial and disconnected areas stay separate where the connection is unverified.
- The Chinese launcher prompts you to extract the entire archive if files are missing and offers a recheck. The complete Windows ZIP still includes its runtime.

**Fixes**

- Sami maps could split into two or three partial views during slow pans. The viewer now retains consecutive views and can restore a previously observed road to an isolated node after a cropped pause, using matching landmarks, positions and edges on the same floor.
- The Blackflow map reader handles more top-edge nodes, partial views under detail panels and some stream layouts. The fix prevents false connections in tested occlusions. Narrow map history views retain nine navigation slots.

**Upgrading and saves**

- From public v0.35.2, back up the portable folder, select the matching delta or full ZIP under Settings → 08 版本更新 and keep using the original root launcher. Keep your four theme profiles. Do not extract the delta manually.
- For a new installation, fully extract the ZIP into a writable folder and open 00-第一次使用请先看.txt. Keep the old folder when switching channels. Separate profiles are not merged automatically.

**Known limitations**

- This release retains the approved round 131 strategy and 18 model files and updates two map readers. Development replays, historical coordinates and off-screen tests do not establish live accuracy. Physical Tab input was not tested in a live game.
- Partial history shows observed information and may leave nodes unknown. A connected path does not guarantee sufficient actions or resources. Base XP of 36 for Sami emergency battles on floors 5 and 6 is an estimate. Check the actual result.

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| [Ceobe-Bento-v0.36.0-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.0/Ceobe-Bento-v0.36.0-source.zip) | 128,283,763 | `6e299182834316e0b5cd9b83e8df1f2b8227b2eea8d0f58b827e72e26ebabc42` |
| [Ceobe-Bento-v0.36.0-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.0/Ceobe-Bento-v0.36.0-win-x64.zip) | 253,018,804 | `4aff5188593170e36d1e8746bd3200d2215c4f2a7b56d76493dcabcc24719fa1` |
| [Ceobe-Bento-v0.35.2-to-v0.36.0-win-x64.delta.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.0/Ceobe-Bento-v0.35.2-to-v0.36.0-win-x64.delta.zip) | 13,146,798 | `62c9b6ffdbdf3c15017ea21455d7d443acbb8c00a5d88c4ba7f653a50db0220d` |

## v0.35.2

[GitHub Release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.35.2)

小刻免费开源。首次打开请先阅读使用声明，想全程离线可以直接选「严格离线启动」。右上角「公告」随时可查安全提示，下载前请核对 Rhitta122/Ceobe-Bento-Public。

**新增功能**

- 首次正常启动先显示五项说明，涵盖非官方身份、使用风险、隐私、建议局限和素材权属。阅读框默认不勾选。可从「公告 → 使用声明」或「设置 → 数据与隐私 → 查看声明」重读。
- 主窗口右上角新增「公告」，集中查看防仿冒提醒、使用指南和版本消息。开启启动检查后，可以随原有的版本检查读取当前版公告。

**体验改进**

- 在声明页选择「严格离线启动」，本次运行切换四个主题都保持离线，原偏好不变。声明修订号由四主题共用，正常升级无需反复确认。
- 可勾选「下次公告更新前不再显示」。发现新版和下载校验完成会分开提醒，点「稍后」仍保留已准备的文件。窗口在后台、浮栏使用中或编辑笔记时暂缓自动弹出。

**问题修复**

- 修复首次声明与升级试启动衔接时的误回退风险。在声明页退出会保留待启用版本，也不会记为已读。下次从原根目录打开可继续确认。

**升级与存档**

- 从公开版 v0.35.1 升级，请先备份便携目录，再用「设置 → 08 版本更新」选择对应增量包或完整包。继续使用原根目录的中文启动器和四主题原档。请勿手工解压增量包。
- 新安装或从其他渠道迁入，请将完整包解压至新的可写目录并保留旧档。独立目录不会自动合并记录。

**已知限制**

- 本版沿用第 131 轮已验收的策略和识图模型。新盲测仍暂停。离屏测试与模拟升级未覆盖真实游戏内的实体 Tab 或所有网络环境。
- 启动检查关闭或严格离线时只显示本地公告。已读记录损坏、丢失或声明内容修订后需要重新确认。独立演示模式不会代为确认。

### English

Ceobe’s Bento is free and open source. Read the first-run statement and choose 严格离线启动 to stay offline. Open 公告 at the top right for safety tips. Verify that your download comes from Rhitta122/Ceobe-Bento-Public.

**New features**

- A five-part statement covers the unofficial project, risks, privacy, advice limitations and asset ownership. The box starts unchecked. Reopen it from 公告 → 使用声明 or 设置 → 数据与隐私 → 查看声明.
- The new 公告 button brings together fraud warnings, help and version information. If startup checks are enabled, the existing update request can also carry a notice for the installed version.

**Improvements**

- The first-run offline option applies across all four themes for this session and leaves preferences intact. Themes share one statement revision. Routine upgrades retain the acknowledgement.
- Mute the current notice until it changes. Separate prompts distinguish an available update from a verified download. 稍后 keeps the prepared files. Automatic prompts wait while the window is inactive, the overlay is in use or a note is being edited.

**Fixes**

- Fixed a rollback risk when closing the first-run prompt during trial activation. Closing it keeps the update pending and the statement unread. Reopen the original launcher to continue.

**Upgrading and saves**

- From public v0.35.1, back up the portable folder and choose the matching delta or the full ZIP under Settings → 08 版本更新. Keep using the original root launcher and shared profiles. Do not extract a delta manually.
- For a new installation or a channel change, extract the full ZIP into a new writable folder and keep the old saves. Separate profiles are not merged automatically.

**Known limitations**

- The R131 strategy and vision models are unchanged. New blind evaluation remains paused. Off-screen checks and simulated upgrades do not cover physical Tab input in a live game or every network environment.
- With startup checks off or in offline mode, notices come from local content. Missing or damaged receipts and substantive statement revisions prompt a new confirmation. Demo mode never accepts it on your behalf.

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| [Ceobe-Bento-v0.35.2-source.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.2/Ceobe-Bento-v0.35.2-source.zip) | 119,851,796 | `770a55578520e439db7b256ca5ab3acecca6ac1475cb326ff7e49a8d2198acda` |
| [Ceobe-Bento-v0.35.2-win-x64.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.2/Ceobe-Bento-v0.35.2-win-x64.zip) | 244,564,646 | `0bbc6c4371b20fc7453bd74d9630378acffec79653a8c3c11b2e69a10d999b74` |
| [Ceobe-Bento-v0.35.1-to-v0.35.2-win-x64.delta.zip](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.2/Ceobe-Bento-v0.35.1-to-v0.35.2-win-x64.delta.zip) | 4,686,216 | `11fa86927c39e0262ffc58ccabc15bda733a53a71e28ecd82114057a7c3e3109` |

## v0.35.1

[Windows x64 免安装包](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.1/Ceobe-Bento-v0.35.1-win-x64.zip) · [桌面源码](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.1/Ceobe-Bento-v0.35.1-source.zip) · [校验值](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.35.1)

### 中文

- 玩家与维护者共用同一套程序、四主题 UI、地图与招募模型。新版保留原版的地图比较、隐藏节点候选、Tab 浮栏、藏品正反查、战斗推演和本局复盘。
- 旧案例随客户端提供。可回看萨米相似地图和首领战前抓位，也能在萨卡兹查到对应干员与原作分 P。旧案例不计入新盲测成绩。详见[案例说明](docs/cases/案例说明.md)。
- 新版会拦截缺少必要模型或录像索引的更新包。程序与公开反馈分别使用独立入口。首次转到公开版请备份旧目录，手动下载并独立解压。旧渠道不支持此次增量升级。首次启动可直接使用随包图片与本地模型。
- v0.13.0 更新器上限为 16 MiB，请手动下载并独立解压，保留旧记录。桌面程序未签名。演示数据和历史观测不能保证新对局的识别或路线收益。
- 来源、版权与使用范围见[桌面资源明细](DESKTOP_SOURCES.md)及[免责声明](DISCLAIMER.md)。

### English

- Players and maintainers share the same four themes, local models and desktop tools, including map comparison, hidden-node estimates, the Tab overlay, two-way relic lookup, battle planning and run review.
- The historical index supports similar-map examples, Sami pre-battle recruitment and Sarkaz source video lookup. Published cases are excluded from future blind scores. See the [casebook](docs/cases/CASEBOOK.md).
- The app rejects updates missing required model files or replay indexes. Update and feedback channels are separate. Back up the previous folder and extract the Windows ZIP separately. No cross-channel delta is available. The bundled images and local models work on first launch.
- The v0.13.0 updater has a 16 MiB limit. Download manually, extract separately and keep your previous records. The app is unsigned. Examples do not guarantee recognition accuracy or future outcomes.
- Read the [desktop inventory](DESKTOP_SOURCES.md) and [disclaimer](DISCLAIMER.md).

### 桌面附件 · Release assets

| ZIP | Bytes | SHA-256 |
| --- | ---: | --- |
| Ceobe-Bento-v0.35.1-win-x64.zip | 244,541,144 | `4f8ea9465322e2fc2df853f6629f08b9e314531b9c9700c8534a45f019450602` |
| Ceobe-Bento-v0.35.1-source.zip | 119,829,492 | `35e578ac243870b1916ccd6813ebe1366f9f67bf60bd81c6583190be975b0b15` |

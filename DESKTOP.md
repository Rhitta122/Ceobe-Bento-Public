# 桌面项目介绍 · Desktop companion

**[下载 72 页新手指南 PDF](https://raw.githubusercontent.com/Rhitta122/Ceobe-Bento-Public/v0.37.1/app/%E5%B0%8F%E5%88%BB%E7%9A%84%E8%82%89%E9%B8%BD%E4%BE%BF%E5%BD%93-%E6%96%B0%E6%89%8B%E5%85%A5%E9%97%A8%E6%8C%87%E5%8D%97.pdf)**　启动问题看第 2 页，操作索引看第 19 页。第 20 页讲拖图，第 34 页记树洞，第 41～42 页核对整券与练度，第 45 页算希望，第 55 页核价，第 69 页找回记录。

**[Windows x64 免安装包](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip)** · [对应桌面源码](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip) · [更新与修复](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1) · [版本记录](CHANGELOG.md)

**v0.37.1 · Windows x64** 保留小刻首页、四主题识图和 Tab 浮栏。打开「本局参谋 → 路线」，点格查依据、切换路线看消耗。v0.13.0 需要手动下载并解压到新的可写目录，保留旧版及「便当记录」。

**公开版 v0.37.0 升级**　先备份，再用「设置 → 08 版本更新」选择[配对增量包](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.0-to-v0.37.1-win-x64.delta.zip)或完整包。从原根目录启动，四主题继续使用原档。请勿解压增量包覆盖旧文件。

**从其他渠道切换**　请先保存进度，退出旧助手并备份整个旧目录。手动核对发布页的 SHA-256，将 Windows ZIP 完整解压到新的可写目录。请勿覆盖旧目录或用旧版更新器载入。

**第一次打开**　完整解压后，双击「小刻的肉鸽便当.exe」。四主题图片、识图模板和本地模型都在包里，无需旧目录或 API 密钥。先阅读五项使用声明并勾选。选择「确认并继续」按原设置启动，或选「严格离线启动」让本次四主题全程离线。退出不记录已读，重新打开可以继续。

[四主题首页与通关画面](README.md#四主题图鉴) · [四种玩法演示](README.md#四种玩法) · [English gallery](README_EN.md#gallery)

| 桌面版 v0.37.1 | 能做什么 | 使用边界 |
| --- | --- | --- |
| 黑流树海、界园、萨卡兹、萨米 | 按当前主题识别地图，结合已招阵容、资源、目标结局提供提示 | 各主题机制分开计算，缺信息时需要玩家确认 |
| 结局和关卡 | 提示前置与事件，预览部分关卡的敌人路线、停留和分支 | 看到事件标题不会自动确认已取得信物。等待参数不能当实战倒计时 |
| 关卡笔记 | 确认关卡后用 Tab 写笔记或回看，本地保存为 Markdown | 普通与紧急分开。手动导入单张截图不触发实战笔记 |
| 招募与藏品 | 按出战角色、队伍缺口和已持有藏品比较券面，也可从商店反查受益干员 | 先比较再确认取得。满血目标的击数按等额伤害、无回复估算 |
| 外观与设置 | 四主题界面、向导形象、动效、减少动画和高对比度，Ctrl + 逗号打开设置 | 主客户端为简中官服 PC，模拟器裁边和 16∶9 取景仍在试验 |
| 萨米支援提示 | 黄沙风向、哨兵分流等，保留手选和恢复自动 | 黄沙与禁区的若干特殊支援缺少直接实战正例，未确认不等于没有 |
| 分辨率 | 推荐 1080p 或 1440p | 4K 与 8K 仅完成合成画面 OCR 检查，不能保证实战表现 |

## v0.37.1 常用功能怎么用

**本次更新**　黑流树海招募券翻页后，可以保留原名单，再补进下一屏的人。打开「本局参谋 → 招募」，先核对名字、等级和实价。新手指南第 41、42 页有主窗和 Tab 示例，第 61 页可查四主题的预算与路线提醒。

先核对是否为同一张券，再补入漏掉的人。模糊的等级先留空，免费和未知价格分开看。新权重仍在验证，本版沿用上版的推荐模型。

**这一局先看哪里？** 进入游戏后，慢拖地图并给前后两屏留出一列重叠。按 Tab 查看合图，留意「只读」和「上次合图」标记。即使整图分片，选中两格之间已显示「经过」几格时，仍可查看这段路径。

**黑流树海**　玩「旧日重燃」时，先看灰坑前缺哪类干员，再比较花费希望和存希望。去黄商店时，零件试算会考虑换件后的空位和行动力。

**界园与萨卡兹**　界园可在地图的「树洞手记」里逐格记录。萨卡兹背包翻页后，先看当前页与已见名单，再逐件确认。看到「仅核价」时请核对游戏画面，小刻不会自动购买。

### 长图怎么接起来

先在地图一端停稳，往另一端慢拖，前后两屏留几个相同节点，最后再停一下。在 **地图 → 地图回看 → 整层路线** 依次点起点和终点。遇到断线，先拖回缺口补读。萨米可直接在「本层合图」上规划，换回「原视野」核对单屏。其他主题的局部图只用来回看，连通还要再核对行动力和机制。

这张券用不用？在 **升级希望** 里核对等级、经验和希望，比较普通和紧急作战获胜后的余额。若先拿券后打仗，请按当前余额算。萨米五、六层紧急的基础经验暂按 36 估算。

[看四主题实图示例](docs/SCREENS.md) · [72 页入门指南](app/小刻的肉鸽便当-新手入门指南.pdf) · [首次使用说明](app/00-第一次使用请先看.txt)

右上角「公告」可查看安全警示和使用声明。勾选「下次公告更新前不再显示」仍可收到新版提醒。[看看新界面](docs/SCREENS.md)

| 想做什么 | 入口和用法 |
| --- | --- |
| 这张券该不该为首领花希望 | 在「本局参谋 → 招募 → 决战准备」选关卡，核对已有干员能用的技能和券上实价。四主题共 39 个关卡及变体标识，试选不会推进结局。 |
| 编队满了，酒神能换谁 | 选好目标和实际券价，点「满编 · 试换一人」或「看酒神可换谁」。对照原队员离开后的职责缺口、剩余希望和下一场需要的人。到藏品页标记想留下的主力。 |
| 下人前想知道还差几费 | 「打法 → 试排前三人」按当前手牌价逐个扣费、扣部署位。酒神的猫、电弧的搭档等另点「试算落地」。 |
| 队伍满了，为了首领要换谁 | 在「本局参谋 → 招募」选好首领，核对编队、希望和券价，点「比较」。先看「只换一人」的下场人和技能，再核对换人后少了哪一手。其他人的技能保持不变。 |
| 拿酒神还是留希望 | 萨米二结局看二技能能否把木裂引开，黑流的畸症看一技能能否打到本体。若有 8 希望，券价 7，后手需留 4，就还差 3。 |
| 有没有便宜点的替代 | 有合适人选时会列出价格差和余量。便宜的人回不来、挡不住或要持续交费时，先核对风险。相同分工也要另核伤害和生存。零希望仍占这张券。 |
| 萨米三结局，底路还能走吗？ | 把「自深处的一瞥」加入路线，再看「本局参谋 → 路线」。确认底路紧急、命运所指和每次纵移的抗干扰。地图正在改写时先重读。确认哨兵后，在「连打取舍」核对两路对空、接投影刃的人选和开装置时机。 |
| 萨卡兹一结局，能走就能进战吗？ | 选「憧憬未来」。负荷 34、临界点 22 时，减 1 能走，共减 12 才清晰。到「排起手」核实战场部署位，不拿编队人数代替。 |
| 得偿所愿要不要全拿？ | 持有「美愿时代的留恋」时，在「藏品 → 掉落与商店」比较三件免费候选。只剩 3 缕构想，全拿会花光。单取能保留 2 缕纵移、1 缕付费刷新。先核对下条路是否需要。 |
| 行商战后怎么比较免费商品？ | 萨米或萨卡兹确认余下商品全免后点「战后 0 锭」。领一件就重看。券价和后续招募希望分开算。四个主题都能从「关键波次」选敌人看路线示意，只有核过路径的萨米关卡才连线。 |
| 哪个结局要先补人？ | 在「结局」把目标加入路线，点「结局对策」。四主题共 18 个结局。在「本局参谋 → 路线 / 招募 → 连打取舍」核对上阵人选、可用技能和还要保留的资源。进了目标关后先看本战。 |
| 买了能少一项负面吗？ | 萨米四结局，在商店打开「整店比较」。假设有 55 锭、3 抗干扰、19 希望，无预留。花 16 锭买「安玛的爱」只剩 39 锭。没有替代物时仍有一项负面，有可交的「树痕之盔」则能从一项降到零。 |
| 反馈发出去了吗？ | 在「设置 → 09 问题反馈」看回执。若显示「提交结果待确认」，复制反馈编号，点「核对回执」。搜索可能有延迟，先别重复提交。 |
| 哪一步还有选择？ | 打开「个人数据 → 转折复盘」。按记录选一步，把两种做法和当时资源填进去。比较后核实可执行性，点「加入对照」。顶栏会指出最早能调整的已核步骤。离开清空试算。 |
| 费用够就能下人吗？ | 「落地」分开看当前标价、空位和回场。零费干员也可能占部署位。暂等填 0 费、0 位和 0 秒，还须确认这段空窗扛得住。 |
| 连打还要留多少钱？ | 从「结局 → 连打取舍」或有目标时的「本局参谋 → 路线」进入。萨米第七层已完成重构就选「三步已过」，释放额外预留。黑流第五层只看见定位报价时先不扣锭。手填预留始终单独保留。 |
| 目标干员迟迟不来怎么办？ | 从「招募」输入当前普通券的实价，点「比较 → 连打取舍」。核对当前在队的人能否顶住最近一战，再看下次补位要留的希望。暂离的人和未来可能拿到的资源不能填当前缺口。 |
| 这波谁还来得及？ | 在主窗或 Tab 的「本局参谋 → 打法」选关，点「关键波次」。选接线、对空、治疗、反隐或爆发。从「招募」带入实价券面，可先比较已编队、替补与这张券。 |
| 换区后还要等多久？ | 点「换区重填」，用新手牌核费用、回场、解封和开技时间。比如 10 秒回场、2 秒解封、23 秒预热，至少要留 35 秒。只核一个岗位，射程、走位和伤害看现场。 |
| 券面看好酒神，就要花希望吗？ | 招募榜会考虑清杂等日常分工。决战准备先看沿途能否守住。关键波次只查这一次能否及时诱导。若圣聆初雪能带三技能，先核她身边的通路和原分工。缺远处反复回拉时，再比较酒神二技能的猫费与冷却。 |
| 货架上最好的一件就值得买吗？ | 读到货架后点「购买建议 → 整店比较」。Tab 浮栏可点「买什么」或「优先看」。先看谁受益和买完还剩多少。只小幅提升时可留钱，确认最后一家后再比较。 |
| 想留希望，怎么决定买几件？ | 在「刷新与取锭」填现有希望和要留合计。若现有 3 想留 9，玻璃小鸟和红色蝴蝶结在单倍条件下能补齐。若只差 2，优先看够用的低价单件。每次变价、购买或刷新后先重读。 |
| 把钱花出去，这件还划算吗 | 进「本局参谋 → 藏品 → 掉落与商店」，填标价后点「按标价比较」，已加入比较的点「改标价」。萨卡兹持有金酒之杯，手上 24 锭，再拿骑士戒律·新编，免费多 20 攻速。若花 5 锭，余 19 锭，净增 8。这个例子假设没到上限。 |
| 能给谁用，还剩多少提升 | 点「谁能用 → 试算前后」，填干员原始数值。面板接近 600 时只算剩余攻速空间。黑流树海的单人藏品用过却不知给了谁，先点「已用或待核，暂停预览」。 |
| 两处都要站人，先招谁 | 从主窗口或 Tab 浮栏打开「本局参谋 → 招募」。录入实价，点「比较 → 首波补位」。先看现队和替补能不能接住，再看这张券。两处各需一人时用它，同一格能兼顾时看原榜。 |
| 第一张下完，第二张赶得上吗 | 两人总预算包含第一张。合计能花 35 费，第一人花 18 费，第二人最多还可用 17 费。开场字幕消失后点「核手牌与冷却」填实价。换区或变价后重填，临时人手和开技时机再核。 |
| 零希望要不要先招 | 黑流树海有待确认归属的零食盒等藏品时，打开「本局参谋 → 招募 → 试算人选」。先比较眼前人选和后手，再决定是否用券。免费进阶也可能用掉机会。 |
| 希望已经扣过了吗 | 四主题先录入券面实价。若点选后希望变少，打开「核对预扣」选择此人。标价 6、预扣后余 2，点选前应为 8。取消选中核对，避免再减 6。 |
| 折扣能不能用 | 萨米看首招星级，萨卡兹分首招与进阶。多个优惠不明时填实价。界园有临渊符先看实际留存上限，已生效的格子不用再加。 |
| 先行一步要派人吗 | 打开「本局参谋 → 路线 → 未来三步 → 试算希望」，填入预计招募价 0 至 12。对比派人与不派的余额，另留的希望不能花。切到备选路线会保留试价，按「还原」清除手填值。 |
| 为什么 5/5 还能攒到 7/7 | 例如萨米二结局缺诱导，先确认队伍能守住下一战。普通「先行一步」选「咨询当地土著」可同时增加希望与上限。若酒神标价 7 且没有预留，5/5 可攒到够招。若要另留 2，希望仍差 2。 |
| 路上拿的希望什么时候能花 | 萨卡兹进格收益要确认解锁。界园先核留存券和折后价。黑流的「融雪」、休息与离开险路各有结算时点。进店后先看买券的锭，再看招人的希望。 |
| 下一波谁来得及换线 | 「本局参谋 → 招募」录入实价，点「比较」。有相关人选时展开「撤退后，谁能赶回来？」，按实际节奏填 1 至 120 秒。假设还有 20 秒，按基础值砾余 2 秒、孑差 5 秒。点开技能再看落地能不能阻挡。 |
| 读秒怎么和游戏不同 | 萨米有「辩论」的当前格可试算减 30%。圣卫铳骑在场时手撤可试算翻倍。黑棺和托生莲座可能让读秒停住，先备另一人。只算单项，潜能、模组、叠加和不足一秒的差距请核对底栏。 |
| 电弧的赛柯只要 2 费，为什么还提示放不下 | 界园「打法」里分开确认减费与部署位。战斗精通Ⅰ减 9 费，精二并取得对应提升Ⅱ、到过第 4 层后才可确认免位。看手牌填 2 费时不会再扣一次。 |
| 招来酒神，连猫一起下要多少费 | 在「招募」看首放，在「打法」展开试算。若精一酒神只吃到「支柱-突破」，本人约 14 费，二技能的猫另 5 费。猫可用时，两张约 19 费。首放估算可用实价覆盖。 |
| 沙盘要不要买第二张 | 「行商货架」预览对出战干员的影响。双盘能定位，每人共加 5 费，先看第一波能否接住。界园持有「鲍老板的凭证」时，从 12 锭买到剩 11 锭还会少 1 开场费。 |
| 酒神换进来，开局能守住吗 | 试换时点原队员，展开「对照开局费用」。首人挡一、单人挡二、分守两路各算一次。若换完守两路从 21 费涨到 26 费，只有 22 费开局就还差 4 费。先看能否等到回费，或者保留低费队员。 |
| 第一人落地后，牌换价了 | 在「打法」里确认第一人已下，按剩余人名填新牌价、当前费用和余位。只想重新核价就点「重填价格与余位」。费用和退场返费均照画面填。 |
| 阿米娅能不能用别的职业券进阶 | 在队形态唯一、精一且可用时，录入近卫、术师或医疗相关券上的真实报价。进阶不重复计入队伍人数。 |
| 萨卡兹换场与奖励 | 「授法」先核对莲座送达名单，按亮起的手牌试排。持有「美愿时代的留恋」时，去「路线 → 试算得偿所愿」比较招募和付款后的优先项。 |
| 招到就能揭隐吗 | 在招募页检查「两步试算」。银灰要精二后才能靠天赋持续揭隐。凛御银灰二技能有时间、方向和人数限制。达不到条件就先保住这场的战力。 |
| 花希望前还能选谁 | 若零希望人选也能补同一项稳定职责，先比较余额与付费人选多出的条件收益。进阶试算不能保证拿到下一张券。 |
| 黑流树海什么时候派人 | 在路线页切换主路与备选，查看「先行一步」后还有几步接战。出门前若没有已知战斗，再看派替补还是休息补希望。三结局先核对树源分支。 |
| 已经带了酒神 | 先看对应首领。在黑流「畸症」想用一技能束缚，先核实对空、承伤和治疗。攻击回技会受转火、断档影响。 |
| 萨米二结局怎么选酒神 | 萨米之熵和虚无之偶都可用精一酒神二技能把木裂引回火力区。先看蓝门方向、落猫位置和已有诱导手段。队伍有急缺或希望要留给下一战时，优先解决眼前问题。 |
| 下一张券还没来 | 在招募页试留希望，再从路线页或 Tab 看未来三步。遇到未明格或交付条件时先核实，避免把没见到的券算进战力。 |
| 招完还能留多少希望 | 在「本局参谋 → 招募 → 希望试算」按本张券的实际价格比较。先标记想留给谁，再看低费补位是否影响后续招募或进阶。 |
| 值不值得买 | 在行商处保持游戏在前台，按 Tab 打开「优先看」或「买什么」。点「刷新与取锭」，核对随身锭、存款和已取次数。可以给刷新后的一至两件新货留预算，逐件看先买会差多少。 |
| 界园能否保住 99 费 | 在「藏品 → 谁能用」选已持有的奔兽战车、驮垒或“苍桐”，填写当前费用、上限及实际部署价。 |
| 确认已有藏品 | 在持有页按 Tab 点「核对」。去掉不想补入的项，再点「确认补入」。可整批撤销。商品预览不会进包。 |
| 回看刚才的分岔 | 主窗口或浮栏的「地图 → 地图回看」。按层翻页，拖动平移，滚轮缩放。四主题可回看同层视野。先核对合图，再查已读道路。 |
| 安排接下来几步 | 「本局参谋」可核实出战与后备、看双人搭配和主备路线后续三步。黑流「连打 → 抓位取舍」可比较现在招、留给后战、兼得或暂缓。 |

**Tab 没反应时**，先切回游戏前台。官服 PC 端取消过辅助权限，可在主窗口点「Tab 没反应？」重新授权本目录的 Tide.Tab.exe，或改用 F7–F10。**想隐藏采集黄框**，在「设置 → 02 识图与浮栏」开启「无黄框识别」。它只在本次运行有效，授权不成功仍可正常识图。两种权限相互独立。

普通希望加成没有补上实际缺口时，助手会建议先留钱。新货预算由你填写，刷新或购买后请按新画面重算。助手不会代买、刷新、取款或自动入账。[查看全部新增、修复和已知限制](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1)

## 试一条备选路线

黑流树海按步标行动力，界园区分已亮朱线和试算烛火的金色虚线，萨卡兹分开列出纵移、刷新和事件花费，萨米标出抗干扰消耗。可以按「大图」展开，按「对照」保留选中的方案返回。节点频率、开图评分和相似局记录含义各异，实际揭晓后再核对。

「藏品 → 掉落与商店」会区分实价比较与免费取得的全图鉴梯度。先看出战主力、当前缺口和付款后余量。结束本组比较时，主窗口和浮栏同步清空候选。

## 软件在本地做什么

桌面版使用 Windows 窗口画面捕获及 OCR。为选择窗口、定位浮栏和响应快捷键，会用到窗口标题、进程标识、前台状态和键盘快捷键信息。官服 PC 端的 Tab 辅助程序可能触发权限提示。它不代替玩家操作游戏。个人记录和开荒笔记保存在本机。

## 什么时候会联网

打开外站时浏览器会访问相应站点。黑流树海的 Tomimi 链接可能携带难度、楼层、源石锭及部分物品信息。桌面版的严格离线模式关闭外站跳转、在线复盘、在线反馈和更新检查。

**资源更新默认关闭。** 「设置 → 08 版本更新 → 资源更新」与程序包分开。没有内置的资源仓库或可信签名指纹。仅当你另行核实 GitHub 公开来源和公钥指纹后，才保存来源、检查资源或导入对应的签名资源 ZIP。无需填写访问令牌。在线只取变动包，对局和识图结束后再生效。有旧版时可切回。

**反馈由你决定是否公开。** 右上「反馈」或「设置 → 09 问题反馈」可预览、复制和离线导出。本机诊断默认保留最近 7 天、最多 240 条，可关闭或清空。默认不附日志。可选的复现脚本只按文本读取。截图会压缩并移除元数据，画面里的 UID、昵称和聊天须在添加前自行遮挡。

在软件中登录 GitHub 设备授权后，还要确认身份、报告和附件。只有再点确认公开提交，才会以你的身份发送至[公开反馈仓库](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues)。工单及附件所有人可见。截图以折叠编码保存，复制整段截图代码，在便当点「查看工单截图」离线查看。若显示「提交结果待确认」，先用「核对回执」按反馈编号查询公开工单，或去 GitHub 核对。每个档案只记最近一次回执的编号。应用不会自动重发。

四个主题可以配置自己的 AI 接口，默认未连接。目前仅萨米特定隐藏节点支持可选战后文字复盘。保存设置不会发起请求。逐次预览并确认后，所选服务接收文字和必要的认证信息，不附截图、开荒笔记或数据库。会话密钥不写入档案，切换主题、退出或开启严格离线后清除。已发送的请求可能产生费用。

后续同渠道升级请保留根目录入口和记录。切换前先备份，回退程序保留最新记录。分开的进度不会自动合并。Mirror酱和国内备用源仍未启用。

## Desktop overview

**[Download the 72-page beginner’s guide (PDF in Chinese)](https://raw.githubusercontent.com/Rhitta122/Ceobe-Bento-Public/v0.37.1/app/%E5%B0%8F%E5%88%BB%E7%9A%84%E8%82%89%E9%B8%BD%E4%BE%BF%E5%BD%93-%E6%96%B0%E6%89%8B%E5%85%A5%E9%97%A8%E6%8C%87%E5%8D%97.pdf)**　See page 2 for troubleshooting, 19 for the task index, 20 for panning, 34 for tree hollows, 41–42 for vouchers and levels, 45 for Hope, 55 for prices and 69 for recovering saves.

**[Windows x64 portable app](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-win-x64.zip)** · [Desktop source](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.1-source.zip) · [Release notes](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.37.1) · [Changelog](CHANGELOG.md)

Keep the old folder and its saves. The v0.13.0 updater has a 16 MiB limit. Download manually and extract separately.

The Windows app targets the Simplified Chinese PC client. Read the selected window with F5, toggle the in-game overlay with Tab and compare recruitment and relic options with your current squad. Check uncertain results against the game. Emulator support is experimental.

Use 本局参谋 → 路线 to compare paths and inspect uncertain stops. Blackflow tracks actions step by step. Jie Garden separates lit connections from estimated candle use. Sarkaz itemizes movement, rerolls and events. Sami marks vertical travel costs. Toggle 大图 and 对照 to inspect a larger map without losing your selection.

Use 藏品 → 掉落与商店 to compare actual shop prices or browse tiers assuming free acquisition. Consider your deployed squad, missing roles and remaining reserves. Closing the current offer group clears it in both the main window and the overlay.

## Using v0.37.1

**What changed**　On a Blackflow Forest recruitment voucher, keep the first page and add candidates from the next. Check names, levels and actual costs under 本局参谋 → 招募. See pages 41–42 of the Chinese guide for the main window and Tab, and page 61 for budget and route checks.

Check that the voucher is the same before adding names. Leave unclear levels blank and distinguish unknown prices from free offers. This release retains the previous recommendation models.

**Start with the map.** Leave a column in common while panning and use Tab to inspect the joined view. A path between two selected nodes can still exist on a map split into sections. Check the read-only and previous-map labels before following a route.

**Blackflow Forest**　Check squad gaps and the Hope you need to save before the fourth ending. When comparing parts, check the slots and actions left after an exchange.

**Sui and Sarkaz**　Save tree hollow notes by cell in Sui. In Sarkaz, check which items are visible now and which were seen earlier before confirming inventory. Verify prices in the game. The app never purchases for you.

### Follow a long floor across screens

Pause at one edge of the map, pan slowly with a few nodes in common between views, and pause at the other edge. Open **地图 → 地图回看 → 整层路线** and select a start and an end. Move back over any gap to scan it again. In Sami, plan on 本层合图 or return to 原视野. Partial views in other themes are for review. Check actions and event requirements before following a path.

Open **升级希望** to compare the Hope remaining after a regular or emergency win. If the voucher comes first, spend only what you have. The base 36 XP shown for emergency battles on Sami floors 5 and 6 is an estimate.

[Four theme examples](docs/SCREENS.md) · [72-page guide in Chinese](app/小刻的肉鸽便当-新手入门指南.pdf) · [First-use notes](app/00-第一次使用请先看.txt)

Open 公告 at the top right to review safety tips and the statement. Muting notices leaves update prompts enabled. [See the new screens](docs/SCREENS.md)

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

The game hotkey helper may request elevation. External guides may receive URL parameters. Optional Sami reviews send only confirmed text and required credentials to your chosen service. To disable network features from the first launch, run 本次严格离线.cmd.

**Resource updates are off by default.** Settings 08 → 资源更新 is separate from program upgrades. No resource feed or publisher fingerprint is preset. Independently verify the public GitHub repository and signing-key fingerprint before saving the source, checking for changes or importing a matching signed resource ZIP. No access token is needed. Online updates fetch only changed packages. Activation waits until the run and capture are idle. You can revert if a previous pack exists.

**You decide what becomes public.** Open 反馈 or Settings 09 to preview, copy or export locally. Diagnostics keep up to 240 entries for seven days by default. You can turn them off or clear them. Logs are excluded by default. Optional scripts are read as text. Images are compressed and stripped of metadata. Mask IDs, names and chat before attaching an image.

Device login does not submit a report. Review your account, text and attachments before confirming publication under your account in the [public feedback tracker](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues). Everyone can see the issue and its attachments. Images are encoded in a collapsed section. Copy the entire image code into 查看工单截图 to view it offline. If delivery is uncertain, select 核对回执 to look up your feedback ID or check GitHub. Only the latest receipt number is kept in each profile. The app will not resubmit automatically.

For future updates on this channel, retain the root launcher and back up all records. The CLI at the repository root is a separate project.

**On public v0.37.0?** Back up your portable folder. Choose the [matching delta](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.37.1/Ceobe-Bento-v0.37.0-to-v0.37.1-win-x64.delta.zip) or full ZIP in Settings → 08 版本更新. Keep using the original root launcher and profiles. Do not extract a delta by hand.

**Switching channels?** Save your progress, close the old app and back up its folder. Check the SHA-256 on the release page and extract the Windows ZIP into a fresh writable folder. Keep your old installation intact and skip its updater.

**First launch**　Extract the entire ZIP and run 小刻的肉鸽便当.exe. It includes the artwork, recognition templates and local models for all four themes. You need no prior installation or API key. Read the five statements and tick the box. 确认并继续 uses your settings. 严格离线启动 keeps this session offline across all themes. Exiting leaves the prompt unread.

[使用说明](使用说明.md) · [来源和使用边界](DESKTOP_SOURCES.md) · [案例核对](docs/cases/案例说明.md) · [English casebook](docs/cases/CASEBOOK.md)

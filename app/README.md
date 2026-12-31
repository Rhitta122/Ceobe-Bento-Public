# 小刻的肉鸽便当 v0.37.2

Windows x64 · 黑流树海、界园、萨卡兹、萨米

本工具免费、非官方，由时夜维护。与鹰角网络、游戏运营方、MAA 和各资料站无隶属关系，未获官方背书。游戏原图、角色、名称、文字和商标的权利归相应权利人。AGPL-3.0-only 适用于项目有权许可的自有代码。详见[素材来源和使用声明](PROVENANCE.md)。感谢[里雪りあ](https://www.bilibili.com/video/BV15Eaa6AErJ/)带来的灵感，感谢 MAA 团队、资料站维护者、开源贡献者、分享实战的玩家和小霁（OpenAI Codex）。

**本版变化**　打开小刻时，如果首页出现「有资源更新」，点「查看更新」先看说明。想下载再点「下载变更」。[新手入门指南](小刻的肉鸽便当-新手入门指南.pdf) 共 76 页。第 2 页按问题查找，第 19 页按操作跳转。进阶确认看第 45 页，整店试算看第 56 页，程序升级和更新资源看第 70 至 72 页。

**本局参谋**　进阶后，核对姓名和精英阶段，确认是原有队员才点「已核实精二」。等级数字不能证明精英阶段。遇到「先比较得失」先看免费人选能否补上同样的岗位。普通店同价并列时任选一件，试算只扣一次。

**翻页补人**　进「本局参谋 → 招募」，把同一张券翻到下一屏。停稳后点「读券面 → 核对补人」，对着游戏看「拟补入」，再点「确认同券补入」。只想补一个人、核对临招或进阶时点「逐个核」。遇到另一张券先清空。主窗和 Tab 见指南第 41、42 页。

**核对等级和实价**　输入「刻刀@30=2」表示 30 级、花 2 希望。等级看不清时留空。等级用于核对和比较免费备选，不能推算精英化、技能或模组。补名字不会替你选择或写入本局队伍。确认临招前要同时看清临招标记和 0 希望。

**核对预算**　更新了黑流黄商店的刷新费、萨米重构购物、界园兑换预留和萨卡兹路线提示。见指南第 63 页。编入上限看能带几人，部署位看当前战场还能放几人。仍沿用上版的 18 份模型文件。

**黑流树海**　打开「结局」核对「旧日重燃」需要的信物。黄商店的零件试算会扣除预留和确定要花的移动费用。想卖掉手里最后一件零件时，先看换完还剩什么。战后「成功通过」指上一关，查新关请展开节点详情。详见第 29 至 33 页和第 56 至 62 页。

**界园**　在地图中打开「树洞手记」，按位置分别记下拾遗、易与、祸乱。易与可以先读货架。刷新后另记一页，是否买到由你确认。详见第 34 至 36 页。

**四主题**　在游戏里慢拖地图，前后留一列重叠，按 Tab 查看合图。提示「分为 2 片」时，先看左侧所选两格是否已经相通。核对余额看第 38 页，招募冲突看第 44 页，旧背包快照看第 50 页，仅核价的商品看第 57 页。

**地图使用**　先在地图一侧停一下，缓慢拖过这一层，再在另一侧停稳。「地图 → 地图回看 → 整层路线」可以选起点、终点，检查已经读到的道路。萨米在主地图就能对合图规划路线。只看到了局部时，请让相邻两屏多保留几个相同节点。四个主题的地图、资源和策略均已随包提供。上版的录像检索、战前抓位、相似地图案例和更新缺件检查全部保留。

**怎么看案例**　资料里的“留出”记录了当时的评测分组。已随软件提供的旧案例现仅作参考和版本回归，不能证明模型面对全新录像时的准确率。例子不代表当前局必然发生，也不代表抓取后胜率。新盲测资料不随软件分发。

**For players and contributors**　This build keeps the complete maps, model parameters and replay links. Updates must include the model files and replay indexes. Historical evaluation examples are available for reference and regression tests. They are retired from blind evaluation. The new private evaluation set is excluded from this distribution.


**第一次使用**　完整解压，先看同目录的 TXT 或《小刻的肉鸽便当-新手入门指南.pdf》，再双击「小刻的肉鸽便当.exe」。从主地图打开「升级希望」，分别试算普通、紧急作战后下一张券的预算。

**从公开版 v0.37.1 升级**，请先备份便携目录，再打开「设置 → 08 版本更新」。可选择匹配的增量包或完整包。若从 0.37.0 或更早版本升级，请用完整包。校验后继续从原根目录的中文启动器进入，四个主题沿用原档。首次看到使用声明时可以退出，下次从同一入口重开会继续这次升级。不要手动解压增量包。

**首次正常打开**，小刻先展示五项使用声明。请逐项阅读，手动勾选后选择「确认并继续」或「严格离线启动」。后者只影响本次运行，切换主题仍保持离线。退出或按 Esc 不记录已读。四个主题共用声明修订号，声明内容没有实质变化时，常规升级不用重复确认。体验脚本使用演示档，不会替你确认。

**主窗口右上角的「公告」** 可以查看安全警示、使用指南、版本更新和使用声明。「设置 → 数据与隐私 → 查看声明」也能重读。勾选「下次公告更新前不再显示」后，四个主题共用偏好。发现新版和更新就绪仍会单独提醒，可以点「稍后」。小刻不收取下载费用，请核对发布仓库，勿向他人提供密码、验证码或密钥。

**新安装时，将整个 Windows ZIP 解压到新的可写目录，双击「小刻的肉鸽便当.exe」。** 从 v0.13.0 升级请手动下载。旧更新器只接受 16 MiB 以内的精简版文件，无法安装完整版。保留之前的文件夹和「便当记录」，不要混拷到「我的记录」。

- 首页左侧可以换一张小刻，右侧选择主题。先看「预览浮栏」，或点「探索地图」开始。
- 官方 PC 客户端打开完整地图后，在助手按 F5 读取，也可以拖入截图。回到游戏，按 Tab 开关浮栏。游戏本身也可能响应 Tab。
- 在「本局参谋 → 路线」切换首选和备选，点格看依据。点「大图」展开，再点「对照」收回。黑流看行动力，界园看票价与烛火，萨卡兹看构想，萨米看抗干扰。
- 「本局参谋 → 藏品」可比较掉落、商店和本局已招干员，确认获得后才计入背包。「伤害与生存」能对比同一目标的单击和所需击数，假设对方满血、伤害等额且不回复。
- **首次打开即可离线使用。** 四主题图鉴、小刻形象、识图模板和本地模型已随包提供。启动时在本机核对 1,920 个图片路径、115 项其他资料和 26 个识图脚本，无需旧目录、补图下载或 API 密钥。可在首次声明选择严格离线，也可用「本次严格离线.cmd」。一般启动会按设置检查程序更新。外部 AI 默认未连接。
- 本工具不会代打。请核对地图、资源、敌人阶段和触发条件。隐藏节点为估计，结算以游戏为准。若出现安全告警，停止使用并核实来源，切勿关闭防护。

[使用说明](使用说明.md) · [素材与许可](PROVENANCE.md) · [资源清单](Bento.Resources.json) · [文件摘要](SHA256SUMS.txt)

## 先过眼前这一格

- **萨米三结局**　把「自深处的一瞥」加入路线。获得路网后，核对最下方的通路、紧急作战和命运所指。纵向移动要花抗干扰。画面正在改写时，等提示消失再读图。进决战后，在「本局参谋」核对实际关名，再看装置和接敌顺序。
- **萨卡兹一结局**　选择「憧憬未来」，在「连打取舍」看思绪负荷。比如负荷 34、临界点 22，至少减 1 才能走，共减 12 才能清晰。提前留给后面的构想要扣掉。开战未下人时，在「排起手」确认实际部署上限。
- **招募与商店**　先核券价、当前编队、已持有藏品和预留。打开萨米或萨卡兹商店，已打赢行商且剩余商品全免时，点「战后 0 锭」再确认。买券和用希望招人要分开算。离开这页后重新核价。
- **同名卡按主题核对**　例如 28 锭、3 希望，6 锭购买「游戏室管理员权限卡-γ」，先有合适的精一干员可升，再付足 6 锭。没有其他修正时，付款余 22 锭。萨米另得 4 锭、1 希望，到账后为 26 锭、4 希望。萨卡兹另得 3 锭，到账后为 25 锭、3 希望。
- **萨卡兹藏品**　在「本局参谋 → 藏品 → 掉落与商店」把三件都按「免费掉落」加入比较。已持有「美愿时代的留恋」时，对照得偿所愿里全拿另需的 3 缕构想和下一步留路代价。

## 这件藏品值得现在买么？

在「结局」里把目标加入路线，先看「结局对策」。到「本局参谋 → 路线」或「招募」看「连打取舍」。商店再核实随身锭、实际标价、要留下的钱和已有信物。四个主题可选 18 个结局。查关只看条件，进入战斗和拿到信物仍需确认。

譬如萨米四结局，3 抗干扰、19 希望、55 锭、没有预留。花 16 锭买「安玛的爱」，手里只剩 39。没别的信物时仍要受一项负面。若还有「树痕之盔」可交，盔修设施，爱替供能，才有机会三步都付清。即便负面数不变，代价也可以从少 12 点目标生命上限变成少带 4 人。人数或目标生命上限吃紧时，填好「必带人数」与「最低上限」再比。

购买确认框里的「源石锭数量不足」被拆成多段时，应用会在同一按钮内核对。描述中的「数量不足」与确认按钮分开读。确认按钮没读清时，先核标价，不给购买首推。手动改价不会解锁，请让小刻重读。界园行商被赶走后，点「藏品 → 本局持有 → 行商记录」，下次规划把空店当作通路。

右上角「反馈」现在会区分「提交成功」和「提交结果待确认」。遇到后者请先复制反馈编号，再点「核对回执」。搜不到也可能是收录有延迟，请勿急着重发。

## 想知道哪一步还有得选？

进「个人数据」，选好这局，再点「转折复盘」。点当时的步骤，给两种做法起个名字，再比一次。譬如只剩 3 点目标生命，放走一个扣 2 的敌人，下一波还要留 2 点。原案只余 1，若能优先拦下它、改放扣 1 的目标，就恰好守住底线。先核实挡得住、别路还有人，再勾选确认、点「加入对照」。

- 加入多步后，最早有依据的改选排在上面。失败、重开或险胜可自己标注。资料不全或结果随机就保留疑点。离开页面会清空试算。
- 四个主题的地图、路线与回看采用各自的线网、图例与色彩。首页、关卡、藏品、笔记、个人数据和设置的排版也一并更新。
- 「设置 → 08 版本更新 → 资源更新」可以单独检查签名资料与模型。资源更新与程序升级各自独立。小刻已经填好官方公开仓库 Rhitta122/Ceobe-Bento-Public 和签名公钥指纹。无需登录，也不用自己复制指纹。请保留预填来源。不要在这里输入令牌、私钥或账号密码。
- 默认只检查，有变化时在首页提示。点「查看更新」只会打开详情。没有横条可在「资源更新」里点「检查资源」。如果显示一致，就不用再下载。关闭启动检查或启用严格离线后不会在启动时联网。
- 核对内容和大小后，点「下载变更」。下载可取消，校验不通过时继续用原版。希望以后自动下载，可以主动开启「自动更新」。普通资料等本局结束、暂停识别且小刻空闲时再生效。游戏理解、视觉识别、抓位和藏品推荐等模型需要正常退出小刻再打开。程序本身仍须用「程序更新」。首批签名清单对应 18 份随包模型，看到版本一致属正常。
- 想回退时，结束本局并暂停识别，点「切回上一版」或「切回随程序附带」。如涉及模型，按提示退出并重新打开。回退后自动检查会暂停。离线更新请用「导入资源包」选择可信的签名 ZIP，勿当作程序升级包解压。
- 右上「反馈」或「设置 → 09 问题反馈」支持预览和本地导出。选择提交到 [GitHub 反馈仓库](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues) 会公开账号、报告和所选附件。请先遮挡 UID，再登录核对。反馈与程序下载使用不同仓库。

## 设置 → 08 版本更新

**首次切换到公开渠道，请手动安装完整包。** 先保存进度，关闭助手并备份旧目录。核对 Windows ZIP 的 SHA-256 后，解压到单独的可写目录。不要覆盖旧版或混用不同渠道的增量包。

原有存档仍在原根目录。首次可在新目录用「体验萨米.cmd」核对界面。若要接着玩旧档，请继续从原根目录打开原版，直到完成单独的存档迁移。两份记录不会自动合并。

从 v0.17.0 或更早版本迁移前请保存进度。不要手工混合「便当记录」与「我的记录」，也不要删掉旧版本目录。

在同一新根目录下，后续版本可以准备匹配的增量包或完整包，启用前再备份记录。请一直打开根目录的中文入口。不要单独挪动「便当版本」里的程序，也不要把更新包覆盖解压到原目录。回退只切换程序。详细步骤见使用说明。

## 按目标备战

在「本局参谋 → 招募」选实际要打的关，核对已招人员、出战限制和券价。在「决战准备」里查看能到场的各个岗位与所需技能。回到「路线」可对照未来三步。选错关可点「恢复跟随当前关和结局」。

萨米二结局对付木裂时，可以用酒神二技能把它重新引进火力区。精一可用。战线、对空、希望或编队位有缺口时，先解决眼前的风险。

黑流「畸症」则先保住治疗、承伤和对空，再看酒神一技能能不能持续打到本体。「路线」会提示派遣之后还要不要接战，前路未明先留人。

需要反隐时，核对券上人选何时能用、能覆盖几秒。比如首招精一银灰还没有反隐天赋。「两步试算」把首招和以后进阶分开，显示首招余额和预估还要留的希望。

## 这一层先保哪件事？

打开「结局 → 连打取舍」。加入路线以后，也能从「本局参谋 → 路线」进入。左边先看现在这步、理由和退路。右边填实际看到的消耗，再试着改一项。招募时先在「本局参谋 → 招募」填普通券和实价，点「比较」，再打开「连打取舍」核对手里的人和希望。

比如在黑流，离店要走两点行动力，虽然付得起，手头只剩一点就得改道或核实代步。界园可试送一位治疗入卷，看看途中会缺谁。萨卡兹算路费和事件要分先后。萨米的安玛的爱能替一次，换到下一步就重新点清余额。试算可重填，返回清空，不改阵容、路线和背包。

## 这波谁还赶得上？

在「本局参谋 → 打法」选定关卡，点「关键波次」。准备抓人时可以从招募页带着已核过的券面进来。先核重点敌人从哪里来，再按可用费、空位和接敌前的秒数找首选和备选。换区后点「换区重填」，按当下牌面改费用和冷却。试算不会替你招人、改队或放技能。 打「授法」切到无忧觉，先点姓名确认莲座送达。

## 这家店要不要花钱？

读到货架后，在主窗口点「购买建议」，或在 Tab 浮栏点「买什么」或「优先看」，再选「整店比较」。先核对余额和标价。需要留希望时，在「刷新与取锭」里填「现有希望」和「要留合计」。回来就能看只买一件、按条件补第二件或本页先留钱的理由。留钱时锭还在手里。

## 拿了这件，主力还能多吃多少加成？

打开「本局参谋 → 藏品 → 掉落与商店」。选中一件藏品，在「锭」右边填实价，点「按标价比较」。如果已经加进比较，按钮叫「改标价」。看到提示后再核买后余额和每位受益人的净变化。想看别的队员，点「谁能用 → 试算前后」并填入个人数据。试算不改持有和余额。

## 两个位置都要人，这张券用不用？

在主窗口或 Tab 浮栏打开「本局参谋 → 招募」，按画面填入券面和实价，点「比较」后选「首波补位」。先选两处各自的任务，再填第一张可用部署费、两张合计预算和剩余部署位。开场字样消失后到「核手牌与冷却」填实际牌价。能用编队解决就留希望，人数不够再看替补和新人。只有一处缺口、同一个人能兼顾时，回到原榜比较。

## 免费招募可能用掉哪件藏品？

在主窗口或 Tab 打开「本局参谋 → 招募」。黑流树海已记下零食盒等下一位生效的藏品，又没确认接手人时，点「试算人选」。选本券的人和一个假设的后手，比一比技能和代价。确认零希望的招募或进阶也可能用掉机会。若是末券，只看眼前。

点人后希望提前减少，可按「姓名=实价」填写，点「核对预扣」。例如余额显示 2/19，实价 6，若已预扣，点选前应为 8/19。取消选中并核对原余额，再返回比较。试算不会花希望、记录干员或自动指定藏品归属。

## 先派人还是先攒希望？

在主窗口或 Tab 的「本局参谋 → 路线 → 未来三步」打开「试算希望」。选预计招募价，再切换路线。沿途遇到普通「先行一步」时，比较派一人和不派的希望差额。请以实际到手的奖励、券面和最终报价为准。

例如萨米难度 15，目标锁定「虚无之偶」。当前为 5/5 希望，能保住前排、治疗和对空，缺诱导手段时，酒神可按辅助券标准首招 7 希望试算。若同层下一个节点是行商，选「咨询当地土著」可到 7/7。派人则先按 5 算。若另留 2，希望 7 只能花 5。纵移仍要付抗干扰，行商能不能买券和券上有没有酒神要另看。

## 下一波还剩 20 秒，谁来接？

在主窗口或 Tab 的「本局参谋 → 招募」核对队伍、技能、希望和预留。填入实际券面，点「比较」。有相关人选时，展开「撤退后，谁能赶回来？」。可以试填特种券 `傀影=7 砾=0 孑=0`，再换成你看到的价格。

按基础时间，20 秒后砾有 2 秒余量，孑还差 5 秒。换成 25 秒，孑恰好转好，还要看持续费用和能否及时落地。如果只是换一路挡一下，能用的零希望选择可以给后手省下希望。把队友换成替身使要再考虑一次，替身只能守原格。萨米这场有「辩论」时可以单独试算减时。萨卡兹遇到黑棺或莲座时，别把停表的时间算进去。请按游戏内实际冷却、空位和地形确认。

## 队伍满了，这张券值不值得花

在主窗口或 Tab 浮栏打开「本局参谋 → 招募」。选定下一场首领，核对实际编队、技能、人数上限、希望和要留给下一张券的预算，录入本券姓名和价格，点「比较」。例如特种券填 `傀影=7 砾=0 红=3`，以你屏幕上的价格为准。

有合适的满编方案时，先看「只换一人」。它会写明谁下场、换入者用几技能、花多少、还剩多少。点「看…可换谁」查看每种替换。另一人能以更低价格补位时，一起对比省下的希望和减少的职责余量。若只需要一个机动位，零希望的砾也许够用。若需要输出，要另看技能和伤害。两人花费同时展示，每次只试一人。

萨米二结局想用酒神引开木裂，先看精一二技能、猫能否落在可达格，还有没有希望留给下一战。黑流树海打畸症，要用的是一技能，先保证承伤、对空和治疗。没有完整价格就先补录。试算不会代选、扣费或改编队。

## 先看这局能不能下得来

- **本局参谋 → 招募**　有适用的已持有藏品时，候选人下方会显示「首放」。例如「支柱-突破」让精一酒神从基础 16 费降到约 14 费。二技能的猫基础另算 5 费。两张合计约 19 费，仍要等召唤物可用。
- **行商货架 / 藏品 → 掉落与商店**　先看改价影响哪些出战干员。黑流树海拿齐两张沙盘可以定位，单人费用合计增加 5。界园有「鲍老板的凭证」时，从 12 锭花到 11 锭，开场少 1 费。比较候选不会扣钱或记为已获得。
- **本局参谋 → 打法**　片头消失后再核手牌。真实费用包括当时生效的修正，填一次即可。未确认持有、首次落地后的变化和召唤物实价需要另核。实际放人前若变价，请重填。
- **界园 → 打法 → 电弧**　按战斗精通Ⅰ的进度核实赛柯是否减 9 费、免部署位。手填实价不会再减一次。

## 满编和落地

- 「本局参谋 → 招募」录好目标、满编名单和实际券价后，点「满编 · 试换一人」或「看某人可换谁」。点一名原队员看换后的分工、代价和下一战缺口。主力可以在藏品页标记。试换不会改动编队。
- 在「打法」点「试排前三人」，按顺序填当前可用费用、剩余部署位和每人的手牌价。酒神的猫等另点「试算落地」。萨卡兹「授法」进入后场前，先核对莲座送达的人。
- 萨卡兹持有「美愿时代的留恋」时，在「路线」点「试算得偿所愿」，看看现在花钱或招人会不会改变下一项。

### 满编换人后，开局还来得及吗

在「满编 · 试换一人」里点原队员，展开「对照开局费用」。按关卡需要选「首人挡一」「单人挡二」或「分守两路」。空白用基础费和可确认的固定修正试算。遇到随机改价、比例折扣或条件不明时，先核对手牌。有实际手牌时填价格、开场可用费和剩余部署位。若常规阻挡变贵或缺人，先核开局再决定换不换。

回到「打法」试排，首人能下且你已在游戏里部署后，点「确认某人已下」。剩下的人按名字保留。再对照游戏填写最新费用、余位与手牌价。换价了但人还没下，点「重填价格与余位」。

## 预算试算

- **本局参谋 → 招募**　核对当前券价，在「希望试算」比较现在花、改招低价位或留给后续招募和进阶。临招与进阶单独核实。
- **行商购买建议 → 刷新与取锭**　输入本店剩余刷新次数、标价和取款条件。可为刷新后的两件假设商品留钱。收支变化后按新画面重算。
- **本局参谋 → 藏品**　按主题、编队和职业查看受益对象。持有奔兽战车、驮垒或“苍桐”时，打开对应藏品，在「谁能用」填本次部署费，看能否保住 99 费档。

## 其他入口

- **地图 → 地图回看**　按层翻看本局地图。四主题都可在有可靠重叠时合图，按「整层路线」检查连通。
- **本局参谋**　核对编队，查看双人搭配和未来三步。黑流「连打」可以比较现在招和留给后战。
- **Tab 或藏品页**　核对已持有物品，确认后才补缺项。在行商页看「买什么」，先核对价格、余额和预留。
- **设置 → 02 识图与浮栏**　Tab 失效可检查热键助手。无黄框识别需主动开启，只在本次运行使用。

## Quick start

**New in v0.37.2**  Select 查看更新 on the home screen to review available resource updates. The official repository and signing fingerprint are built in. By default the app only checks for updates. Select 下载变更 to download, then restart the app for model changes. The first signed manifest matches the 18 bundled models. The [illustrated Chinese guide](小刻的肉鸽便当-新手入门指南.pdf) has 76 pages. For promotion confirmation see page 45, for shopping decisions see page 56, and for app and resource updates see pages 70–72.

**Blackflow Forest**  Check prerequisites for the fourth ending. Compare parts after allowing for reserves and known movement costs. Before selling the last copy, check which effects you will lose. After a victory, open the next node to check its stage. See pages 29–33 and 58–64.

**Sui**  Use the tree hollow journal on the map to record each location. Check a trade shelf, save a separate entry after refreshing and confirm each purchase yourself. See pages 34–36.

**All four themes**  Leave a column of overlap when panning. Press Tab to review the map. Even on a split map, your selected cells may be connected. Check balances on page 38, recruitment conflicts on page 44, inventory snapshots on page 50 and review-only prices on page 57.

**Map tips**  Pause at one edge, pan slowly across the floor with overlapping views, then pause at the other edge. In 地图 → 地图回看 → 整层路线, select a start and a destination to trace observed roads. In Sami you can also plan directly on a merged board. Separate areas stay separate. The road count alone does not tell you the action cost. Revisit gaps if a view could not be aligned.

Blackflow can now keep a partial view when the top row is clipped or a detail panel is open. Partial readings remain in map history. The new 升级希望 panel compares normal and emergency battle outcomes before spending Hope. A forecast never increases your current balance. Sami floors 5 and 6 use an estimate for emergency experience.

Use the Chinese launcher after extracting the entire archive. The text guide and illustrated PDF are in the same folder. Closing the main window now offers minimize, cancel, or exit.

**Upgrading from public v0.37.1?** Back up your portable folder. In Settings → 08 版本更新, choose the matching delta or the full package. On 0.37.0 or earlier, use the full package. After verification, use the launcher in the original root. Closing the first-run statement pauses activation. The same launcher resumes it next time. Never extract a delta over your files.

**First launch.** Read the five statements and tick the box yourself. Choose 确认并继续 to continue with your settings or 严格离线启动 for one offline session across all four themes. Esc and closing the window leave the statement unread. The revision is shared across themes. Demo runs do not acknowledge it.

**Announcements.** Open 公告 at the top right for safety tips, help, release information and the statement. You can also reopen the statement under 设置 → 数据与隐私 → 查看声明. Muting the current notice preserves version alerts. You can defer them with 稍后. The download is free. Verify the repository and keep passwords, codes and API keys private.

For a new installation, extract the entire Windows x64 ZIP into a new writable folder and keep your previous installation and saves. Switch channels manually. The v0.13.0 updater has a 16 MiB limit. Run **小刻的肉鸽便当.exe** or use **本次严格离线.cmd** for offline startup without update checks. All artwork, maps, local recognition models and decision aids are included. No previous installation, image download or API key is required. External AI is disconnected by default.

Ceobe’s Bento is free, unofficial and independent. No endorsement is implied. [Sources, licensing and corrections](PROVENANCE.md) cover the desktop app, game materials and third-party components separately.

On 本局参谋 → 路线, select an alternative, inspect a node, or switch between 大图 (expanded map) and 对照 (comparison). Check costs against the current run. Unknown nodes remain unconfirmed. In 藏品 → 掉落与商店, the catalog assumes free acquisition. Enter the actual price before you compare a purchase.

Review earlier maps in 地图回看. Check the squad and the next three steps in 本局参谋. Blackflow can compare two fights and recruit budgets. Check the shop price, spendable balance and reserves. Confirm missing inventory entries yourself. Settings 02 offers Tab troubleshooting and optional session-only borderless capture. If Windows declines, capture continues with its usual border.

### Preparing for a boss

In 本局参谋 → 招募, select your actual stage and check your squad, available skills and voucher prices. 决战准备 shows the remaining jobs. Compare the next three steps on 路线. For either version of the second Sami ending, consider 酒神 at Elite 1 with Skill 2 to lure the boss back under fire. Check survival, anti-air, Hope and squad space first.

In Blackflow’s 畸症, consider 酒神 skill 1 only after covering both heals, defense and air targets. On 路线, check whether you still need to fight after dispatch. For invisible enemies, check whether reveal is persistent, tied to an active skill or locked until Elite 2. 两步试算 separates a first hire from a possible later promotion. It never assumes another voucher will drop.

### Check the next move

For Sami ending 3, verify the lower path after obtaining the route map. Budget for vertical moves. Wait for the map to settle after a rewrite, then confirm the actual final stage. For Sarkaz ending 1, a load of 34 against 22 takes one point of relief to move and twelve to clear confusion. In 排起手, enter the deployment limit before placing anyone.

In a Sami or Sarkaz shop, confirm 战后 0 锭 only after winning the shop battle and verifying the remaining stock is free. A free voucher can still cost Hope to use. Compare it with your planned recruits and the next battle. Recheck after each pick.

For 游戏室管理员权限卡-γ, verify that an active unit is eligible for promotion and pay the listed price first. With 28 ingots and 3 Hope, a 6-ingot purchase first leaves 22 ingots. With no other modifiers, the final totals are 26 ingots and 4 Hope in Sami, 25 and 3 in Sarkaz. In 本局参谋 → 藏品 → 掉落与商店, compare three free options with 美愿时代的留恋 held. Taking all three can cost the ideas needed to move or refresh.

### Is this purchase worth the coins?

Add a target under 结局 and check 结局对策. Compare the cost of the next steps in 本局参谋 → 路线 or 招募 → 连打取舍. In Sami, for example, spending 16 out of 55 leaves only 39 for a repair that would cost 50. A usable helmet changes the trade. Check the required squad size and objective life cap before choosing.

The shop checks adjacent fragments of the insufficient funds label in the purchase button. When the label is obscured, verify your funds in the game. A price, parts appraisal and investment balance represent different values.

When the payment button is unreadable, the app withholds the purchase recommendation, even if you edit the price. Under 藏品 → 行商记录, mark a departed merchant in Sui to treat later empty stores as transit.

After posting feedback, a receipt distinguishes a confirmed issue from an uncertain result. Copy the feedback ID and choose 核对回执 to look it up without posting again. Search indexing can take time.

### Where was there still a choice?

Open 个人数据 → 转折复盘 for the selected run. Compare two options at a recorded step. Confirm what was available, check the costs and add the comparison. A plan that just meets the time limit needs a closer look. The earliest supported alternative among your comparisons gives you a place to investigate. It cannot predict a win. Leaving clears the rehearsal.

The four map themes, route views, history and six main pages have updated layouts. Settings 08 separates program packages from signed resources. Strict offline mode blocks online checks. Use the resource panel to switch back to a previous set or the bundled files. The feedback button and Settings 09 offer local export and an optional [public issue tracker](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues). Mask names and IDs before attaching a screenshot. Review the report and confirm posting separately after device login. The program update channel is separate from the issue tracker.

### Which goal can wait?

Open 结局 → 连打取舍. With an ending selected, the same view is available from 本局参谋 → 路线. For recruitment, enter the names and prices on a regular voucher under 本局参谋 → 招募, select 比较, then open 连打取舍. Read the recommendation and fallback on the left. Try changing the costs on the right.

Check the return trip in Blackflow, compare the squad inside and outside the scroll in Sui, check movement before paying for a Sarkaz event, or plan Sami's three repairs without spending a substitute twice. The rehearsal clears when you leave. It does not recruit, buy or confirm story progress. When viewing 时光之沙 or 迈入永恒 on the last floor of Sami, choose 三步已过 if all three repairs are complete. The app drops only the simulated repair cost. A manually reserved amount stays in place.

### Who can be ready for this wave?

Choose a stage under 本局参谋 → 打法 and open 关键波次. To include confirmed recruitment offers, open it from 招募. Check the relevant route, current DP, free slots and the time before contact. Use 本战手牌 to check the confirmed squad. After a zone change, select 换区重填 and enter the new prices and timers. No game actions are taken. For the final phase of 授法, select 无忧觉 and confirm which operators reached the objective on a lotus.

### Should I spend anything in this shop?

After reading a shelf, select 购买建议 in the main window or 买什么 / 优先看 in the Tab overlay. Open 整店比较. Verify your pocket balance and each price. Under 刷新与取锭, enter current Hope and the total to keep. Compare buying one relic, adding a second after checking the first, and walking away with liquid funds. The app makes no transactions.

### What changes if I take this relic?

Open 本局参谋 → 藏品 → 掉落与商店. Select a relic, enter the price beside 锭 and click 按标价比较. For an item already in the comparison, use 改标价. Check the remaining Ingots and net gain. Use 谁能用 → 试算前后 to inspect another operator. A preview never records a purchase.

### Does this voucher solve two opening positions?

From the main window or Tab, open 本局参谋 → 招募, enter the offers and Hope prices, select 比较, then 首波补位. Pick two jobs for different operators. Enter the first deployment limit, the cumulative budget for both, and free deployment slots. Check costs after the opening overlay clears. This preview tests the active team first, then a reserve or a new recruit. It leaves the regular ranking and save untouched.

### What can a free recruit cost?

Open 本局参谋 → 招募 from the main window or Tab. For a pending 黑流树海 effect such as 零食盒, use 试算人选 to compare the current offer with a hypothetical later recruit. A confirmed zero-Hope hire or promotion may consume that effect. Check ownership in the relic list separately.

If selecting a name has already lowered the displayed Hope, enter the exact price as 姓名=实价 and use 核对预扣. A balance of 2/19 after selecting a recruit priced at 6 implies 8/19 before selection. Deselect the name and verify that balance. The preview leaves your record unchanged.

### Dispatch or keep enough Hope?

In the main window or Tab, open 本局参谋 → 路线 → 未来三步 → 试算希望. Set a hypothetical recruitment price and change routes. At an ordinary 先行一步, compare the Hope you could spend at the next shop with and without a dispatch. A reserve stays protected in both cases.

For example, in Sami at difficulty 15, the no-dispatch option can take 5/5 Hope to 7/7. This can cover a standard first hire of 酒神 against 虚无之偶 if you have the right voucher. Reserving 2 leaves only 5 spendable. Travel, voucher availability and actual prices still matter.

### Who can be back for the next wave?

In 本局参谋 → 招募, check team, skills and reserved Hope, enter the voucher prices and choose 比较. For relevant recruits, expand 撤退后，谁能赶回来？. Set the assumed time between retreat and the next contact. With base times and a 20-second gap, Gravel has two seconds to spare and Jaye needs five more. Allow time for deployment and check DP upkeep. A Dollkeeper’s substitute stays on the same tile.

For Sami, try the current tile’s 辩论 effect only after checking the modifier. In Sarkaz, only count time when the cooldown is running. The extra time for manually retreating while the Holy Guard is present can be tried separately. The comparison uses base redeployment times and select individual effects. Check the game for actual cooldowns, available slots, tiles and skill effects. This is an optional planning tool. It never spends Hope or switches operators.

### Compare one swap on a full squad

Open 本局参谋 → 招募 from the main window or the Tab overlay. Confirm the target boss, squad, skills, capacity, Hope and reserve. Enter the operators on this voucher and the prices you actually see, then choose 比较. For example, a Specialist voucher might read `傀影=7 砾=0 红=3`.

When a single swap is feasible, the preview identifies who leaves, the incoming skill, the remaining Hope and the balance if you pass. Check any lost backup and expand each alternative. A cheaper operator may fill the same job while dealing very different damage. A zero-Hope recruit still uses the voucher. For 酒神 in Sami ending two, check the lure from Skill 2. In 黑流树海 against 畸症, check Skill 1 once other roles are covered. No changes are made to your actual squad or funds.

### First deployment cost

In 本局参谋 → 招募, a 首放 line shows fixed cost changes from recorded relics. The shop previews affected field members before purchase. With both sand tables, a pair of operators costs 10 extra DP before other adjustments. In Sui, spending across a multiple of three can lower starting DP if you hold 鲍老板的凭证.

Check the cards once the stage title fades. An operator and a summon have separate prices. Type the final displayed value once. For 电弧 in 界园, confirm the discount and the separate slot exemption for the summon 赛柯. Under 打法, recheck changing prices before each deployment. This preview leaves the party, currency and inventory intact.

### Full teams and deployment

Open 本局参谋 → 招募, confirm the target fight, full lineup and actual ticket prices, then use 满编 · 试换一人 to check a one-for-one swap. Review the roles you would lose and mark core members in 藏品. The preview leaves the recorded team intact. Use 打法 → 试排前三人 to check three consecutive deployments against DP and open slots. Price summons separately in 试算落地. In 授法, count only operators delivered by the lotus. In 萨卡兹, if you own 美愿时代的留恋, open 路线 → 试算得偿所愿 to see how recruitment or spending could change the result.

### Can the new lineup hold the opening?

Select an outgoing operator and open 对照开局费用. Compare one blocker, a single two-block operator or two distinct lanes. Enter current DP, free deployment slots and any known prices. An empty field uses base cost plus applicable fixed changes. Variable prices need a current reading. A higher cost or loss of a regular blocking option calls for a manual check before a swap.

During a deployment preview in 打法, confirm the first operator only after deploying them in the game. The remaining names stay in order. Check DP, slots and each price again, even when only one card moved. Use 重填价格与余位 to reprice the queue without advancing it.

### Budget previews

Confirm the current ticket price in 本局参谋 → 招募 to compare recruiting now against saving Hope for a future recruit or promotion. At the merchant, open 刷新与取锭 to price a refresh, check withdrawal costs and leave room for up to two hypothetical offers. Update balances after each action. In 界园, open an owned 99 DP relic in 藏品 → 谁能用 and enter the current DP, cap and actual deployment cost.

### Settings 08 / Version updates

If you have v0.37.1, back up the folder first, then use the in-app updater. When switching channels, install the full package separately and keep the previous folder. Never unpack a delta over an existing installation.

A fresh folder starts a separate profile. Launch the old version from its original root if you need to continue a saved run. New and old profiles are not merged automatically.

Keep the original installation of v0.17.0 and earlier versions. An independent install does not import or merge save data.

Use the launcher in the new portable root thereafter. The new updater can prepare a matching delta or full build, back up the latest profiles at activation, and switch the program back without restoring older saves. Do not move individual version folders. Automatic download and activation are opt-in. For a public release, no token is required.

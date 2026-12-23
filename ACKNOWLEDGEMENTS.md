# 致社区的一封信 · A letter to the community

致每一位整理游戏资料、维护工具、分享攻略和记录探索过程的博士：

我最初只想在遇到岔路时，能看清楚自己还有多少资源，能不能绕去一次商店。后来才发现，一个看起来简单的答案，背后有很多人做过的工作。有人把难以分辨的图标逐一标注，有人把不同楼层的样本分开统计，也有人愿意保留整场探索，让我们能回到做选择的那一刻。

感谢你们分享方法，也分享失败和例外。它们提醒我们，在画面没读清、条件不完整的时候，给出「请先确认」有多重要。希望这次公开的代码也能让下一位开发者少走一点弯路。

如果你发现署名或用途记录有误，请通过[公开反馈区](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues) 提供公开出处和对应段落。涉及私人资料请勿公开，我们会核对并更正。

—— **时夜**，小刻的肉鸽便当

To the players, editors, developers and creators who made their work available to others,

A simple question about reaching a shop led us to years of community work. Someone had to distinguish similar icons, separate observations by floor and keep a full recording so that we could revisit the moment before a decision. Thank you for sharing the exceptions and the failed attempts as well. They taught us when to ask for confirmation. We hope these tools help the next person get a little further.

— **时夜**, Ceobe’s Bento

## 本次源码直接参考 · Sources for the public engine

- 感谢 [PRTS 主题页](https://prts.wiki/w/沉沦者的黑流树海)、[引擎配件目录](https://prts.wiki/w/沉沦者的黑流树海/引擎配件目录)的编辑者。我们参考机制说明，独立实现行动力与配件规则。
- 感谢 [Kengxxiao 与 ArknightsGameData 贡献者](https://github.com/Kengxxiao/ArknightsGameData/tree/9aeb1e8b025ba6719a299dd915161b92a989af3e)提供配置对照。此仓库不分发原始配置。
- 感谢 [.NET](https://github.com/dotnet/runtime) 和 [PowerShell](https://github.com/PowerShell/PowerShell) 的开发者。工具使用 .NET 标准库，示例验证脚本可用 PowerShell 7 运行。

The public engine independently implements rules described by PRTS and cross-checked against the linked data snapshot. Only synthetic inputs are provided.

## 项目缘起及桌面版研究 · Inspiration and desktop research

桌面版 v0.35.1 的实际随包资源以[桌面源码附件](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.1/Ceobe-Bento-v0.35.1-source.zip)内的 PROVENANCE.md、Bento.Resources.json 和许可证为准。下表也列出只用于研究的来源。列名不代表原作者参与开发或背书。

For shipped assets, consult the notices and resource inventory in the desktop archives. The list below also includes references used for research. Credits do not imply endorsement.

### 灵感与游戏

特别感谢 [里雪りあ的演示](https://www.bilibili.com/video/BV15Eaa6AErJ/)。它让我们开始思考怎样把地图、战前查询与个人记录放在一起。感谢[鹰角网络与《明日方舟》制作团队](https://ak.hypergryph.com/)创造集成战略。桌面向导的部分造型参考了[《123罗德岛！？》](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202)。文档展示项目内的部分小刻同人图及独立演示截图。表情出处、适用范围和权利说明见[首页](README.md#来源与授权)与[来源记录](PROVENANCE.md)。

### 游戏资料、识图与交互

| 来源 | 在桌面项目中的用途 |
| --- | --- |
| [MAA Team 及贡献者](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/6178a74fc5471538b90c66d40d211475b1eeca2c) · [结算模板版本](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/fac60e6c635a93c4dcf21e74ef0dc6535648eaec) | 桌面版实际使用地图构型、视觉模型、模板及衍生矩阵，并参考了[更新设置](https://docs.maa.plus/zh-cn/manual/introduction/others.html)。感谢长期维护这些工具的开发者。 |
| [Tomimi](https://tomimi.dev/zh) · [tanch-p/tomimi-dev](https://github.com/tanch-p/tomimi-dev/tree/caef12ff68ec7e4825c258748dda07db3ec9bca3) · [ArknightsGameResource](https://github.com/yuanyan3060/ArknightsGameResource/tree/fe13b54b9f7e45a38f4bc523f3ec994c8262998a) | 关卡分支、敌人、资源及外链参数 |
| [PRTS](https://prts.wiki/) · [PRTS.Map](https://map.ark-nights.com/areas?category=rogue) · [影语集](https://arkrog.com/) · [路标](https://www.lubiao.wiki/tools/blackstream-route) | 机制、出怪路线、攻略索引、节点与事件统计 |
| [arknights-timeline](https://github.com/SusieGlitter/arknights-timeline/tree/7e80d20d) · [Arkpedia](https://github.com/arkpedia/arkpedia-data) · [明日方舟 B 站 Wiki](https://wiki.biligame.com/arknights/) · [TapTap](https://www.taptap.cn/app/70253) | 波次、技能、事件条件和实战画面对照 |
| [羽瞰点](https://github.com/ze01phyr/Bibeak-Releases) · [TreeSea Reader](https://github.com/MTLxDr/TreeSea_Reader) · [arknights-blacksea-route](https://github.com/kamisamax9/arknights-blacksea-route/tree/ebf9e9b454bbc643f89cfbdb8bbfbe45b2ceb88a) | 工具交互、公开示例及地图研究 |
| [AngelinaISAssistant](https://github.com/bili-510906441/AngelinaISAssistant) · [ArknightsRoguelikeRec](https://github.com/winny727/ArknightsRoguelikeRec) · [ArknightsMapViewer](https://github.com/winny727/ArknightsMapViewer) | 关卡索引、节点记录和移动路径调研 |
| [ArknightsCasterSimulator](https://github.com/coldmist-Luo15/ArknightsCasterSimulator) · [arknights-scripts](https://github.com/tanch-p/arknights-scripts) · [ArkDMGCalc](https://github.com/VcNightMu/ArkDMGCalc) | 战斗模拟、关卡覆盖和技能数值调研 |

### 录像与攻略创作者

感谢 [丶明久](https://space.bilibili.com/1544225)、[凉笙づ](https://space.bilibili.com/402319748)、[萧然Q](https://space.bilibili.com/37804608)、[赭青Hozonri](https://space.bilibili.com/25541639)与仙术杯选手、解说和录像分享者提供的探索实例。感谢[绝命笋干](https://www.bilibili.com/video/BV12NCABZEa3/?t=513)与[人好嘴甜凯尔希](https://www.bilibili.com/video/BV1km1FBJEWa/?t=842)对干员技能及使用条件的讨论。

感谢影语集及[云天口赛高](https://www.bilibili.com/video/BV1LqbAzdEhp/)、[黑蓑影卫攻略组](https://www.bilibili.com/video/BV18ZybBGEte/)、[星海攻略组](https://www.bilibili.com/video/BV1L6bqzQE5g/)、[Klein_yi](https://www.bilibili.com/video/BV16DQUBPEsV/)、Mujica攻略组、神入攻略组、桃金娘攻略组、倾风攻略组、弥星攻略组、小呱不会再、稚生生生生、Nero小黑、糯米糍山雀以及其他分享攻略的作者。

桌面项目曾以公开视频做机制研究、对局观察、学习与独立检验。不同用途分别记录。此处为代表性致谢，命令行版本没有附带视频、抽帧、逐场数据或由录像拟合的权重。欢迎到原作页面支持创作者。

### 桌面开发与研究工具

感谢 [WPF](https://github.com/dotnet/wpf)、[C#/WinRT](https://github.com/microsoft/CsWinRT)、[SQLite](https://www.sqlite.org/)、[Microsoft.Data.Sqlite](https://github.com/dotnet/efcore)、[SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw)、[Python](https://www.python.org/)、[OpenCV](https://github.com/opencv/opencv)、[NumPy](https://github.com/numpy/numpy)、[scikit-learn](https://github.com/scikit-learn/scikit-learn)、[FsCheck](https://github.com/fscheck/FsCheck)、[yt-dlp](https://github.com/yt-dlp/yt-dlp) 与 [FFmpeg](https://ffmpeg.org/) 的贡献者。

同时感谢 [MAPIE](https://github.com/scikit-learn-contrib/MAPIE)、[PaddleSharp](https://github.com/sdcb/PaddleSharp)、[Mirror酱接入指南](https://github.com/MirrorChyan/docs/blob/main/Integration.md)和 [OpenAI API 文档](https://platform.openai.com/docs/)提供的技术参考。提及服务不构成合作、认证或接入承诺。

# 来源与范围 · Provenance

## 桌面版 v0.35.2

桌面版按同一份完整包交付。请参阅[桌面资源明细](DESKTOP_SOURCES.md)和[旧案例说明](docs/cases/案例说明.md)。

One full package serves players and maintainers. See the [desktop inventory](DESKTOP_SOURCES.md) and [retired examples](docs/cases/CASEBOOK.md).

[Windows 免安装包](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.2/Ceobe-Bento-v0.35.2-win-x64.zip)与[配套源码](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.35.2/Ceobe-Bento-v0.35.2-source.zip)包含同一份 2,035 项资源清单。程序包根目录的 PROVENANCE.md 和 Bento.Resources.json 逐类说明来源及校验值。涉及 MAA 的文件另保留 vision/SOURCES.txt、vision/settlement/SOURCES.txt、vision/MAA-LICENSE.txt、MAA-LICENSE.spdx 和 MAA-terms.md 等说明。游戏、美术、文字、数据及第三方资源保留原有权利归属。自有代码许可范围不能扩展到这些资源。两个压缩包均排除了开发训练工具、个人档案、密钥和原始录像。

## 命令行项目 strategy-v0.12.0

仓库根目录保留独立 C# 决策核心、控制台入口、合成样例和测试。桌面工程请使用对应版本的源码附件。以下说明命令行项目。

- 地图规则参考 [PRTS 黑流树海](https://prts.wiki/w/沉沦者的黑流树海) 和[引擎配件目录](https://prts.wiki/w/沉沦者的黑流树海/引擎配件目录)，在开发时与 [ArknightsGameData 的国服配置快照](https://github.com/Kengxxiao/ArknightsGameData/tree/9aeb1e8b025ba6719a299dd915161b92a989af3e)核对。实现为独立编写，规则变化时以当前游戏为准。站点原文和游戏素材未打包。另见 [PRTS 使用说明](https://prts.wiki/w/PRTS:使用帮助)及[版权说明](https://prts.wiki/w/MediaWiki:Copyright/zh)。
- 命令行版只使用确定性规则和启发式搜索。已移除内部实验性的拟合排序权重及对应开关。未导入 MAA 地图模板、路标的历史分布表或录像标签。权重不同可能令受限搜索的结果与内部版不同。
- 阵容分来自用户指定的职责需求、技能可用性、预算、留存和位置限制。样例与测试均使用构造数据。测试数仅描述代码行为，不代表真实对局、胜率或识别精度。
- 项目由时夜发起和维护，使用小霁（OpenAI Codex）辅助编写程序、研究机制、整理说明及复核测试。详细社区来源见[致谢](ACKNOWLEDGEMENTS.md)。

## 文档配图

首页沿用 v0.12.0 的演示截图。[新版图册](docs/SCREENS.md)使用 v0.35.2 的独立演示档。小刻形象是项目的非官方同人重绘，使用了图像生成工具辅助制作。表情造型参考《123罗德岛！？》的[〈跃跃〉第 1 页第 2–4 格](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202)、[〈刻俄柏〉第 2 页第 2 格](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/7494)和[〈火神〉第 1、2 页第 4 格](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/9022)。角色、原作及相关商标的权利归相应权利人。代码许可不授予这些图像或角色的再利用权。

两张路线图直接对应 `samples/routes.jsonl` 的前两个合成输入。所有文档配图放在 `docs/images/`，与发布标签中的命令行工具分开。

## English

The [v0.35.2 desktop release](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.35.2) includes a Windows app and matching source archive. Both carry the same 2,035 listed resources. See the included PROVENANCE.md, Bento.Resources.json and third-party notices for attribution and hashes. Rights to third-party material remain with their respective owners. Developer training tools, raw recordings, personal saves and credentials are excluded.

The **strategy-v0.12.0 CLI** at the repository root contains the decision engine, synthetic samples and tests. It implements movement and resource rules using the references above. Use the separate desktop source asset to build the Windows app.

The CLI uses deterministic heuristics. The experimental fitted ranking function and its input option were removed. Bounded searches may therefore differ from the desktop build. Test results concern synthetic software behavior only. 时夜 leads and maintains the project with AI assistance from 小霁 (OpenAI Codex).

The README retains the original v0.12.0 demo screenshots. The [current gallery](docs/SCREENS.md) uses separate v0.35.2 demo profiles. Ceobe illustrations are unofficial fan redraws made with the help of image generation tools. Poses reference the official comic 《123罗德岛！？》, specifically [0202, page 1, panels 2–4](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202), [7494, page 2, panel 2](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/7494) and [9022, panel 4 on pages 1 and 2](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/9022). Character, comic and trademark rights remain with their holders. The code license does not grant rights to reuse these illustrations or characters.

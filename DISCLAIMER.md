# 使用边界与隐私 · Disclaimer and privacy

小刻的肉鸽便当是玩家独立制作的非官方项目，与鹰角网络及《明日方舟》运营团队没有隶属、赞助、授权或背书关系。

**Windows 桌面版** 使用所选窗口画面、截图及玩家确认的信息进行本地计算。识图、隐藏节点估计和推荐可能出错。普通启动按设置查版，访问外站及主动确认的 AI 请求可能产生网络通信。严格离线入口、备份方法和数据去向见[桌面说明](DESKTOP.md)。

**命令行版** 它读取标准输入、写入标准输出，不连接游戏，不读取游戏内存，不拦截通信，不控制键鼠，不访问网络，也不需要游戏账号、付费 API 或项目服务器。命令行重定向、终端记录或自行共享的文件由使用者管理。请勿在输入或公开问题中填写账号、密钥、身份信息或真实存档。

路线及招募评分取决于输入、规则版本和搜索预算。它们不能揭示游戏真实隐藏结果，也不保证特定收益、最优路线或通关。请结合实际游戏状况自行判断和操作。

请遵守[鹰角网络游戏使用许可及服务协议](https://user.hypergryph.com/protocol/plain/ak/service)与适用游戏规则。开源、离线运行或计算机视觉均不能证明工具已获运营方许可，也不构成账号安全保证。若某项用法被禁止，请停止该用法。

项目自有代码按 [GNU AGPL 第 3 版](LICENSE) 授权，仅适用该版本。角色、商标、游戏内容、第三方作品和链接目标的权利由各自权利人保留。软件按现状提供，担保与责任限制以许可证及适用法律为准。第三方资料的使用范围与更正渠道见[来源说明](PROVENANCE.md)和[致谢](ACKNOWLEDGEMENTS.md)。

## English

Ceobe’s Bento is an independent fan project. It is not affiliated with, sponsored, approved or endorsed by Hypergryph or the operators of Arknights.

The Windows companion uses visible window content, screenshots and player input for local estimates. Update checks, external guides and confirmed AI requests can access the network. Read the [desktop guide](DESKTOP.md#desktop-overview) for offline use, storage and backup guidance.

The CLI reads standard input and writes standard output. It does not connect to the game, read game memory, intercept traffic, control input devices, capture the screen or make network requests. No game account, API key or backend is required. Your shell or file redirection may retain input and output. Keep credentials, personal data and real saves out of public reports.

Scores depend on the input, rules and search budget. They cannot reveal actual hidden game outcomes, predict a win or guarantee an optimal route. You make all decisions and perform all gameplay actions. Follow the applicable game terms, including the [CN service agreement](https://user.hypergryph.com/protocol/plain/ak/service). Open source availability and offline processing do not establish approval or eliminate account risk.

Original code is licensed under [AGPL-3.0-only](LICENSE). Game content, trademarks and third-party materials belong to their respective rights holders. Warranty exclusions and liability limitations apply as set out in the license and applicable law.


## 桌面版素材与使用说明

**小刻提供建议，博士亲自操作。** 这是时夜发起的免费、非官方《明日方舟》集成战略助手。项目独立维护，与鹰角网络、游戏运营方和 MAA 团队没有隶属关系。下列来源与致谢不表示对方参与、授权或推荐本项目。

**玩家和维护者使用同一份 [Windows 完整包](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.1-win-x64.zip)。** 四主题界面、地图识别、隐藏节点估计、招募与路线建议、藏品、Tab 浮栏、录像检索和随包模型都在里面。希望核对实现的开发者请取 [同版本桌面源码](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.1-source.zip)。GitHub 自动生成的 Source code 是仓库快照，根目录另有[离线命令行示例](README.md#本地试跑)。

### 素材来源和使用范围

| 内容 | 来源与使用方式 |
| --- | --- |
| 游戏资料和图标 | 《明日方舟》的角色、原画、文字、商标等权利归上海鹰角网络科技有限公司及相应权利人。四主题图鉴的 1,831 个图标文件涉及 [PRTS](https://prts.wiki/w/MediaWiki:Copyright) 和 [ArknightsGameResource](https://github.com/yuanyan3060/ArknightsGameResource)。包内的图片来源表可逐项核对。 |
| 小刻与界面 | 31 张 Q 版小刻、4 张经典立绘、4 张便当相关配图及 5 张场景。含 AI 辅助绘制的非官方同人图，部分表情参考[《123罗德岛！？》](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202)。[Tomimi](https://tomimi.dev/zh) 站点图标用于外链按钮。 |
| 识图资源 | 感谢 MAA Team 和所有贡献者。使用了 [MAA 地图资源](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/6178a74fc5471538b90c66d40d211475b1eeca2c)和[结算模板](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/fac60e6c635a93c4dcf21e74ef0dc6535648eaec)，涉及 28 张节点及缩放模板、8 张萨米信号图、8 张结算图、黑流构型表和连线模型。版本、转换和许可文件见随包 vision 目录。程序不会调用 MAA 自动操作。 |
| 战例与数据 | 感谢分享实战的玩家。为保留检索和同局战前记录，随包包含从公开视频整理的结构化观察、来源定位和已退役的旧评测案例。请参阅[案例说明与核对脚本](docs/cases/案例说明.md)。不附原片、个人存档、开发密钥、内部训练库或新盲测集。 |

**代码与素材分别适用各自的条款。** 本项目有权授权的自有代码采用 [AGPL-3.0-only](LICENSE)。第三方代码、图像、商标、数据、模型和同人作品保留原有权利。公开可见、标注来源或免费提供都不会自动授予转载、修改或再分发权。请在二次使用前核对[逐项来源](DESKTOP_SOURCES.md)、[游戏服务协议](https://user.hypergryph.com/protocol/plain/ak/service)与上游条款。声明的组织方式参考了 [MAA 使用条款](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/v6.23.5/terms-of-service.md#L119-L125)。

**使用风险与隐私。** 桌面助手根据你选择的窗口、导入的资料和手动输入做本地判断，不读取或修改游戏内存，不注入、不代打。识别和预测可能出错，不能保证通关或账号安全。普通启动按设置查询 GitHub 更新。可选 AI 复盘默认未连接，发送前请检查正文与目标地址。公开提交反馈需另行确认，截图请先遮挡游戏 UID 和私人信息。完全离线请运行「本次严格离线.cmd」。

特别感谢[里雪りあ的演示](https://www.bilibili.com/video/BV15Eaa6AErJ/)给了我们最初的灵感。感谢小霁（OpenAI Codex）参与开发、测试与整理。完整名单见首页[特别感谢](README.md#特别感谢)与[来源与授权](README.md#来源与授权)。如发现署名、素材范围或许可问题，请在[反馈页](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues)提供文件名和可公开核对的出处。需要私下沟通时可先索取联系渠道。我们会核查并按情况补正、替换或移除。

## Desktop materials and use

**Ceobe advises. You play.** Ceobe’s Bento is a free, unofficial companion for Arknights Integrated Strategies, maintained by 时夜. It is independent of Hypergryph, the game operators and the MAA team. Acknowledgements do not imply participation, permission or endorsement.

Players and maintainers use the same [Windows package](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.1-win-x64.zip). It includes all four themes, map recognition, hidden-node estimates, route and recruitment advice, relic tools, the Tab overlay, replay search and local models. Developers can use the [matching desktop source](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/download/v0.36.1/Ceobe-Bento-v0.36.1-source.zip). GitHub’s generated Source code archive is a snapshot of this repository, which also contains a separate [offline CLI example](README_EN.md#run-the-examples).

### Materials and terms of use

| Material | Origin and use |
| --- | --- |
| Game content | Hypergryph and the respective rights holders retain the rights to Arknights characters, illustrations, text and trademarks. The 1,831 icon files across the four themes draw on [PRTS](https://prts.wiki/w/MediaWiki:Copyright) and [ArknightsGameResource](https://github.com/yuanyan3060/ArknightsGameResource). File-level source lists are included. |
| Ceobe and the interface | The app includes 31 chibi illustrations, four full-size portraits, four bento images and five scenes. Some unofficial fan art was made with generative AI. Several poses reference [the official comic](https://comic.hypergryph.com/terra-historicus/comic/6253/episode/0202). The [Tomimi](https://tomimi.dev/zh) favicon marks a link to that site. |
| Recognition | Thanks to the MAA team and contributors for [map resources](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/6178a74fc5471538b90c66d40d211475b1eeca2c) and [result templates](https://github.com/MaaAssistantArknights/MaaAssistantArknights/tree/fac60e6c635a93c4dcf21e74ef0dc6535648eaec). These cover 28 node and zoom templates, eight Sami signals, eight result headings, the Blackflow detector table and a connection model. The vision folder records revisions, conversions and notices. The app does not invoke MAA automation. |
| Replay examples | Structured observations from public videos, original references and retired evaluation examples support search and pre-battle histories. See the [casebook and verification script](docs/cases/CASEBOOK.md). Raw footage, personal saves, developer credentials, the private training library and new blind evaluation data are excluded. |

**Licensing.** [AGPL-3.0-only](LICENSE) covers our own code. Third-party code, images, marks, data, models and fan works retain their respective terms. Free access, credit and a zero price do not grant rights to republish, modify or redistribute them. Check the [source inventory](DESKTOP_SOURCES.md), [game agreement](https://user.hypergryph.com/protocol/plain/ak/service) and relevant upstream terms before reuse. We drew on [MAA’s terms](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/v6.23.5/terms-of-service.md#L119-L125) when organizing this notice.

**Privacy and risk.** The app processes the selected window, imported material and manual input locally. It does not access game memory, inject code or play for you. Recognition and predictions can fail. Clear rates and account safety are not guaranteed. Normal startup can check GitHub for updates. Optional AI review starts disconnected. Check the text and destination before sending. Public feedback requires separate confirmation. Redact game UIDs and personal information from screenshots yourself. Use 本次严格离线.cmd for strict offline mode.

Special thanks to [里雪りあ](https://www.bilibili.com/video/BV15Eaa6AErJ/) for the original idea and to Xiaoji (OpenAI Codex) for development, tests and documentation. See [full credits](README_EN.md#sources-and-acknowledgements). Report attribution or licensing issues through [feedback](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues) with a file name and a public source, or request a private channel. We will review, correct, replace or remove material as appropriate.

### 游戏图像与识别素材的来源

四主题图鉴的 1,831 个图标文件中，1,322 个标注来自 PRTS，509 个来自 ArknightsGameResource。[PRTS 版权页](https://prts.wiki/w/MediaWiki:Copyright)单独说明游戏图像的权利归属，其他站内内容请按[使用帮助](https://prts.wiki/w/PRTS:使用帮助)及各页标注核对。[素材库原版本声明](https://github.com/yuanyan3060/ArknightsGameResource/blob/fe13b54b9f7e45a38f4bc523f3ec994c8262998a/README.md)注明静态资源归鹰角网络，供学习交流。[MAA 对应版本声明](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/f380458967b54995db4faeb05e99a6c79c1f4914/terms-of-service.md)也单列游戏数据的权利归属。Tomimi 的资料来源见[站点说明](https://tomimi.dev/zh/about)。

部分藏品图像也用于悬停识别。程序在本机核对随包文件。若文件缺失或损坏，请核对发布页的 SHA-256，再将完整包解压到新目录。设置中的可选资源更新独立于首次启动。程序图标在构建时嵌入。再分发程序或源码附件前，应分别核实第三方素材的适用范围。

### Where the artwork comes from

Of the 1,831 reference icons, 1,322 are attributed to PRTS and 509 to ArknightsGameResource. [PRTS distinguishes game artwork](https://prts.wiki/w/MediaWiki:Copyright) from [other wiki contributions](https://prts.wiki/w/PRTS:使用帮助). The [asset repository’s notice](https://github.com/yuanyan3060/ArknightsGameResource/blob/fe13b54b9f7e45a38f4bc523f3ec994c8262998a/README.md) reserves rights in the original game assets to Hypergryph. The [MAA terms at the revision we checked](https://github.com/MaaAssistantArknights/MaaAssistantArknights/blob/f380458967b54995db4faeb05e99a6c79c1f4914/terms-of-service.md) also address game resources separately. See [Tomimi’s credits](https://tomimi.dev/zh/about) for its references.

Some relic icons also serve as recognition templates. The app checks the included files locally. If files are missing or damaged, check the ZIP against the SHA-256 on the release page, then extract it into a new folder. Optional resource updates in Settings are separate from first launch. The app icon is embedded at build time. Check third-party terms before redistributing either archive.

## 首次使用与公告 · First run and announcements

启动确认只记录声明修订号。便携根目录的「使用声明已读.txt」与「公告偏好.json」供四主题共用。后者可含已缓存的公告文本和免打扰选择。请勿把这些文件、日志、密钥或存档随问题报告公开。严格离线不检查在线公告。

The portable root stores the statement revision in 使用声明已读.txt. 公告偏好.json can contain cached notice text and mute preferences. All four themes share these files. Keep them, logs, credentials and saves out of public reports. Strict offline mode skips online notices.

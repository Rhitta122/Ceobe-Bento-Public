# 版本记录 · Release notes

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

# 怎样报告一条错误建议

**桌面版** 可在「设置 → 09 问题反馈」先预览内容。给出版本、主题、复现步骤、预期和实际表现即可。先用演示档案复现，勿提交真实存档、完整诊断记录或 API 密钥。

**命令行版** 先把问题缩成最短的合成例子。可以手写连线和技能，把人员名换成 A、B、C，保留会改变结果的数值。请勿附带原始截图、视频、账号、个人路径、存档、浏览器数据或任何授权凭据。

1. 注明程序版本、系统、使用的 SDK 版本以及规则生效条件。
2. 给出一行能复现问题的 JSON、预期第一步、程序实际建议、双方行动后的资源。对尚未查明的机制注明待证实。
3. 如果是规则修正，附公开出处与适用版本。如果是得分偏好，说明会从哪种玩法中获益，哪些打法可能受影响。
4. 在 `checks` 增加失败样例后做最小修改，运行 `--test` 和两组示例。改预算、技能或配件时，再补一个只差一个变量的反例。
5. 仅保留源码与合成数据。发行快照的 `SHA256SUMS` 对应打包时快照，本地改动会导致校验不一致。

提交贡献前，请确认你有权按本项目的 AGPL-3.0-only 许可提供这些改动。请勿加入第三方游戏素材、未获授权的数据、实战视频或个人存档。

## Contributing

For desktop issues, include the version, theme, minimal reproduction steps and expected result. Use a demo profile and preview any text in Settings 09 first. Keep real saves, diagnostic logs and credentials private.

For the CLI, provide a minimal synthetic JSON example, expected behavior, actual output and the SDK version. Add a regression and a nearby counterexample. Run the self-tests and sample checks before opening a pull request. Submit only material you may contribute under AGPL-3.0-only. Keep third-party assets, real recordings and credentials out of the repository.

## 用一张小地图复现路线变化

打开 [routes.jsonl](samples/routes.jsonl)，对照前两行。两行地图、生命、希望和源石锭相同，只有行动力影响这次对比。安装 .NET 10 SDK 后，在仓库根目录用 PowerShell 运行 `./smoke.ps1`，可同时检查这两个例子。无需游戏、API 密钥或个人存档。

| 样例 | 行动力 | 预期第一步 |
| --- | --- | --- |
| enough | 3 | 走向 4 号节点 Merchant |
| scout | 2 | 走向 1 号节点 Scout，按建议走完剩 0 点行动力 |

这张合成地图用于检查资源约束。若建议变了，请写下改动前后的资源、首步和依据，并补一条能让判断反过来的例子。桌面版问题可在[反馈区](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues)提交版本号和最短复现步骤。请先检查公开内容，移除 UID、路径和私人信息。涉及旧战例时，可按[案例核对说明](docs/cases/案例说明.md)注明原作、分 P 和时间点。

## Reproduce a route decision

With the .NET 10 SDK installed, run `./smoke.ps1` in PowerShell from the repository root. The first two lines of [routes.jsonl](samples/routes.jsonl) use the same map. At three energy, `enough` should start at node 4 (Merchant). At two, `scout` should start at node 1 (Scout) and finish with zero energy. This synthetic test needs no game, API key or personal save.

When proposing a fix, include the inputs, the first step before and after the change, and one example where the choice should reverse. Report desktop issues in the [public tracker](https://github.com/Rhitta122/Ceobe-Bento-Feedback/issues) after removing identifiers, local paths and private data. For historical examples see the [casebook](docs/cases/CASEBOOK.md).

## 参与桌面版开发 · Desktop contributions

在 [app/Desktop](app/Desktop/Program.cs) 查看 WPF 程序，按[构建说明](app/构建说明.md)复现。根目录的 Strategy 用于命令行示例。修改抓位时，请写明同一张券在两种阵容下的预期排序、希望、已持藏品和本战能用的队员。请只附最小合成用例，保留主题和触发条件。不要提交存档、凭据或实战原片。

For WPF changes, edit [app/Desktop](app/Desktop/Program.cs) and follow the [build guide](app/构建说明.md). The root Strategy folder powers the CLI examples. For a ranking fix, show how the same ticket should rank with two different squads. Include available Hope, active relics and who can deploy. Keep cases synthetic and leave out player data and credentials.

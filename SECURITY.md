# 安全反馈 · Security

**桌面版** 请从[对应发布页](https://github.com/Rhitta122/Ceobe-Bento-Public/releases/tag/v0.35.2)取得 Windows ZIP 并核对整个文件的 SHA-256。若出现安全告警，请停止运行并核实来源，勿关闭防护。报告问题时只提供版本、主题和最小复现步骤，不要粘贴密钥、截图、私有链接、完整日志或存档。

命令行工具按行解析 UTF-8 JSON，适合本地可信的小规模输入。不要直接面向互联网开放此程序，也不要用它处理未知来源的海量数据。

普通错误请用精简合成样例复现。发现安全问题时，请优先使用 GitHub 仓库 Security 页面提供的私密报告入口（如已启用）。若没有此入口，请先在 Issues 请求私下联系，不要公开漏洞细节、利用步骤、截图、个人目录、密钥或存档。

**反馈工单是公开的。** 桌面反馈登录与程序升级的只读令牌彼此独立。“核对回执”会向 GitHub 查询公开反馈编号。严格离线下不查询。安全事件请勿使用公开工单或附件发送隐私数据。资源更新默认关闭，须另行核实资源仓库与公钥指纹。

**Feedback issues are public.** Feedback sign-in is separate from the updater’s read-only token. Never put confidential data in a public issue or attachment. Resource updates are disabled by default. Independently verify both the source and signing-key fingerprint.

`SHA256SUMS` 用于检查源码快照的文件完整性。请从本仓库获取代码。此清单不能独立证明发布者身份。项目没有以安全认证、游戏官方认可或无风险作为使用承诺。

## English

For Windows, use the named ZIP and SHA-256 in the corresponding release. Stop on security warnings and keep protections active. Report the version, theme and minimal reproduction steps. Keep keys, personal records, private URLs, raw logs and screenshots out of reports.

Use the CLI with small, trusted inputs. Keep it isolated from untrusted traffic. For a security issue, use GitHub’s private reporting option if available. Otherwise request a private contact channel in an issue without posting exploit details, screenshots, credentials or personal records.

The checksum list can detect changed files within a source snapshot. It does not authenticate the publisher. No external security certification is claimed.

## 首次使用与公告 · First run and announcements

启动确认只记录声明修订号。便携根目录的「使用声明已读.txt」与「公告偏好.json」供四主题共用。后者可含已缓存的公告文本和免打扰选择。请勿把这些文件、日志、密钥或存档随问题报告公开。严格离线不检查在线公告。

The portable root stores the statement revision in 使用声明已读.txt. 公告偏好.json can contain cached notice text and mute preferences. All four themes share these files. Keep them, logs, credentials and saves out of public reports. Strict offline mode skips online notices.

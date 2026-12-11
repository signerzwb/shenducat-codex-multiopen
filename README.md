# 神都猫 Codex 多开工具 v1.2

**[下载 Windows v1.2](downloads/ShenduCat-Codex-MultiOpen-v1.2-windows.zip)** · [v1.0 旧版](downloads/ShenduCat-Codex-MultiOpen-v1.0-windows.zip) · [更新说明](CHANGELOG.md)

v1.2 让路由窗口的模型菜单与启动器中配置的 API 模型一致，并修复路由留在后台时的重启提示。升级时将新版解压到新目录；原路由、密钥和对话仍位于原数据目录。先保存正在运行的任务，再退出并用新版重开路由窗口。主 Codex 无需退出。

[English ↓](#english)

一个独立的 Windows 启动器，让同一份原版 Codex 安装同时运行订阅窗口和 API 路由窗口。对话、项目操作仍在原版 Codex 内完成；本工具不包含官方客户端，也不依赖 CC Switch。

![中文首页：启动主 Codex 或路由 Codex](docs/screenshots/home-zh.png)

## 怎么用

1. 先安装并打开 Microsoft Store 版 Codex。双击本工具目录中的 ShenduCatCodex.exe。
2. 点「启动主 Codex」继续用已有订阅；或进「路由设置 → 新建路由」，填 HTTPS API 地址和模型 ID。模型可手填，也可点「拉取模型」搜索并选择。示例地址 https://api.example.com/v1 仅供说明，并不是服务。
3. 保存路由后，在同页「API 密钥」设置 Key。密钥由当前 Windows 用户加密保存，不进源码或聊天；需要时可以替换、移除。
4. 「测连接」不带密钥，仅检查接口可达；401/403 不代表模型已经可用。「验证模型」会发一条短测试消息，可能计费。接入方需要支持 OpenAI Responses API，而不只是 Chat Completions。
5. 从首页选路由，再点「启动路由 Codex」。右上角可切换简体中文／English 或浅色／深色。

![中文路由设置：连接信息与密钥](docs/screenshots/routes-zh.png)

## 使用场景

| 场景 | 主 Codex（订阅） | 路由 Codex（API） |
| --- | --- | --- |
| 实现与验收分开 | 做架构取舍、实现关键改动 | 写测试、复核差异、整理复现步骤 |
| 短任务不带长历史 | 保留长期项目会话和重要决策 | 按一份简短交接跑日志归类、文档、脚本检查 |
| 小范围比模型 | 用主模型做基线或审核 | 用同一份匿名样例比较成本、耗时和结果 |
| 两项工作并行 | 推进功能 | 在独立目录或 Git worktree 做回归或维护 |

**双开本身不会减少 token。** 实际能节省的是重复输入：把当前目标、涉及文件和验收标准整理成短交接，不复制整条主对话；再把适合的任务交给较低成本的模型。两个模型重复跑同一任务也可能更贵。同一仓库要并行编辑时，务必用不同工作目录或 Git worktree。

## 什么时候可以不用 CC Switch

如果你只需要让 **第二套 Windows Codex** 连接一个支持 Responses API 的网关，同时保留第一套订阅，就可以用神都猫完成这一部分：保存多条网关配置、为每条路由设置模型和密钥、从首页选择后启动。比如工作任务用「工作路由」，批量整理用另一个模型的「批处理路由」。更换同一路由的配置后，退出并重开该路由窗口，使新设置生效。

它 **不是 CC Switch 的全面替代品**：不为其他客户端改配置、不启动通用本地转发代理、不在正在运行的会话中热切换，也不自动把请求故障转移给其他供应商。

## 上下文和数据

- 「高级设置」默认收起。64K、128K、256K、512K 和 1M 均为令牌数（1K = 1,000）；预设给出约 90% 的压缩阈值建议，可手动覆盖。它们是客户端请求值，不会提高模型或网关实际支持的上限。
- 「数据位置」显示并打开所选路由的本地目录。默认根目录在 %LOCALAPPDATA%\ShenduCat\CodexMultiOpen\ShenduCatCodexProfiles；每条路由下的 codex-home 存配置、对话和索引，desktop-data 存窗口资料。更改位置不搬家、不覆盖；切回原位置可继续访问旧对话。
- API Key 用 Windows DPAPI 按当前用户、路由 ID 和网关域名／端口保护，另存于本机 credentials 目录。改变网关来源会新建路由，不共用旧密钥或对话。它不是同一 Windows 账号下的进程安全沙箱。
- 公开截图全部使用示例数据；不要提交真实路由、Key、对话和日志。

![展开高级设置：上下文预设及自动压缩](docs/screenshots/advanced-zh.png)

## 构建、兼容性与反馈

- 在源码目录运行：powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -Test。需 Windows 的 .NET Framework 编译工具。不需要为了此项目改变系统的全局脚本策略。
- 运行包内的 EXE 和 Launch-Route.ps1 需要留在同一文件夹。项目不分发任何 OpenAI 官方程序。
- 原版双开是非官方 MSIX 启动方式。原版空白配置并行和数据分离已在 26.1123.13983.0、26.1201.5006.0 验证。未经验证的客户端版本会拦截路由启动，不影响主窗口入口。
- 已测试：本机 UI、主题／语言切换、上下文预设、模拟模型列表、安全的本地凭据存取，以及上述版本原版第二窗口。是否能用真实网关完成原版对话，要用该网关新密钥单独验证。
- 反馈可用 GitHub issues 或 QQ 讨论群 **340983417**。反馈时请附启动器版本、Codex 版本和脱敏错误，不要发送 API Key 或真实对话。

---

<a id="english"></a>

# ShenduCat Codex Multi-Open v1.2

**[Download Windows v1.2](downloads/ShenduCat-Codex-MultiOpen-v1.2-windows.zip)** · [Previous v1.0](downloads/ShenduCat-Codex-MultiOpen-v1.0-windows.zip) · [Release notes](CHANGELOG.md)

v1.2 shows the configured API model in the routed window and adds a visible restart prompt when that route remains in the background. Extract to a new folder; profiles, credentials, and chats remain in their existing data location. Finish ongoing work before restarting the routed window. Leave primary Codex open.

An independent Windows launcher for running a subscription profile and an API-routed profile side by side from the same original Codex desktop installation. You still chat and work in the original Codex app. This project does not bundle the official client or require CC Switch.

![English Home: launch the primary or routed Codex profile](docs/screenshots/home-en.png)

## Quick start

1. Install and open the Microsoft Store version of Codex. Run ShenduCatCodex.exe from the launcher folder.
2. Use **Launch primary** to keep your subscription workflow. For API use, open **Routes → New route**, enter the HTTPS base URL and model ID, and save. **Get models** can list searchable IDs when the gateway exposes them. The example URL https://api.example.com/v1 is a placeholder, not a service.
3. After saving the route, use **API key** to add a key. The launcher encrypts it for your current Windows user. You can replace or remove it later.
4. **Check URL** sends no key and checks reachability only. HTTP 401/403 is not model verification. **Test model** sends one short inference request, which may incur a charge. Use a gateway that supports the OpenAI Responses API, not just Chat Completions.
5. Select the route on **Home** and choose **Launch routed Codex**. Use the top-right controls to switch between Simplified Chinese and English or between Light and Dark.

![English dark route settings with encrypted key status and model controls](docs/screenshots/routes-en.png)

## Ways to use it

| Workflow | Primary Codex (subscription) | Routed Codex (API) |
| --- | --- | --- |
| Implementation and verification | Make architecture decisions and implement critical changes | Write tests, review a diff, or document reproduction steps |
| Short tasks without the long history | Keep the main project discussion and decisions | Triage logs, draft docs, or check scripts from a short handoff |
| Compare models on one narrow case | Provide a baseline or review the result | Compare cost, latency, and quality using the same anonymized sample |
| Run two work streams | Advance a feature | Run regressions or maintenance in a separate directory or Git worktree |

**Running two instances does not reduce token usage by itself.** Avoid resending the full project discussion: hand off the goal, relevant files, and acceptance criteria, and use a lower-cost model where appropriate. Running the same work twice may cost more. Use separate working directories or Git worktrees before letting both instances edit a repository.

## When you can skip CC Switch

If your only goal is to route a **second Windows Codex window** through a Responses-compatible gateway while leaving your subscription profile alone, ShenduCat can cover that part of the workflow. Save several routes, give each its own gateway, model, and key, and choose one before launch. For example, use a work route for interactive coding and a separate model for batch cleanup. After editing a running route, quit and reopen that routed copy to apply the change.

This is **not a full replacement for CC Switch**. It does not configure other apps, run a general-purpose local forwarding proxy, hot-switch an active session, or fail over to another provider automatically.

## Context and local data

- **Advanced** is collapsed by default. The presets 64K, 128K, 256K, 512K, and 1M use decimal token counts. They suggest an auto-compaction threshold of about 90%, which you can override. These are client requests, not guarantees of the model's effective context limit.
- **Storage** displays and opens the selected route folder. The default root is %LOCALAPPDATA%\ShenduCat\CodexMultiOpen\ShenduCatCodexProfiles. Each route has a codex-home for config, chats, and indexes, and a desktop-data directory for window state. Changing location does not move, overwrite, or remove the old files.
- Keys are encrypted separately with Windows DPAPI, scoped to the current Windows user, route ID, and gateway hostname/port. A new gateway origin creates another route, so the old key and conversations are not carried over. This is not a security sandbox between processes running as the same Windows user.
- Screenshots use demo data. Do not commit real routes, keys, chat transcripts, or logs.

## Build, compatibility, and feedback

- From the source folder, run: powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -Test. Uses the Windows .NET Framework build tools. No permanent system-wide policy changes are required.
- Keep the launcher EXE and Launch-Route.ps1 in the same release folder. No official OpenAI binaries are redistributed.
- Parallel launch uses an unofficial Windows MSIX mechanism. Blank-profile isolation was verified on package builds 26.1123.13983.0 and 26.1201.5006.0. Untested builds are blocked for routed launch; the primary launcher remains available.
- Verified: desktop UI, theme and language switching, context presets, mock model catalog, local encrypted key storage, and the original second window on the builds above. Verify a native conversation with your gateway separately.
- Feedback: GitHub Issues or QQ group **340983417**. Report your launcher and Codex versions and a sanitized error. Do not include keys or private conversations.
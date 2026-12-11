# v1.3

- 移除 Windows Codex 版本号白名单；新版可直接尝试启动路由 Codex。
- 保留路由配置、对话目录和进程隔离检查。

- Removed the Windows Codex version allowlist so updated builds can attempt routed launch.
- Preserved route configuration, conversation directory, and process isolation checks.

# v1.2

- 路由版的模型菜单只提供该路由设置的 API 模型。主 Codex 不变。
- The routed Codex model menu uses the API model configured for that route. Primary Codex is unchanged.

# v1.1.1

- 启动提示在显示期间置前。
- Launch dialogs stay in front while open.

# v1.1 更新说明 / Release notes

- 当前路由没有窗口但仍在后台时，启动器提供取消或确认结束后再启动。不会结束主 Codex 或其他路由。
- If the selected route is running without a window, cancel or confirm ending it before relaunching. Primary Codex and other routes are not stopped.

# v1.0 更新说明 / Release notes

## 简体中文
- 原版 Codex 订阅／API 双开，各路由独立保存配置和对话。
- Windows 浅色、深色外观和简体中文／英文切换。
- 多路由设置、模型目录、连接检测、上下文预设和本机加密密钥。
- 存放位置可查看和更改；不会自动搬移历史。

## English
- Run original subscription and API-routed Codex profiles side by side, with separate chats and settings.
- Switch between Windows-style light/dark themes and Simplified Chinese/English.
- Manage routes, browse model IDs, check a gateway, set context presets, and save locally encrypted credentials.
- View or switch a route storage root without automatically moving old chats.
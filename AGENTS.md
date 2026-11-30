# FGAesQ 项目发布规范

- 发布目标固定为项目根目录的 `app`。每次发布都覆盖这里的旧版，保证 `Open FGAesQ.cmd` 和 `FGAesQ.cmd` 启动本次发布的程序。
- 使用 `dotnet publish .\src\Desktop\FGAesQ.csproj -c Release` 和项目默认的 `PublishDir`。独立目录只用于构建验证或保存回滚备份。
- 发布完成后检查 `app\FGAesQ.exe` 和 `app\FGAesQ.Cli.exe`。便携 ZIP 按现有打包配置生成到 `bin\Release-Archives`。

## 后台操作

- 本机数据集测试、状态检查、构建和发布默认在后台执行。测试和检查优先使用 `FGAesQ.cmd`、`app\FGAesQ.Cli.exe`、日志及 `.fgaesq.json`，并在对话中展示结果。
- 桌面版启动和前台窗口操作仅用于用户明确要求的界面演示或交互测试。

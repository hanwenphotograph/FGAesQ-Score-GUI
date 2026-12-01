# FGAesQ 项目发布规范

- 发布即更新本地安装。默认目标为项目根目录的 `app`，覆盖安装桌面程序、命令行和 `app\inference` 中的 Python 推理代码，供 `Open FGAesQ.cmd` 和 `FGAesQ.cmd` 启动。
- 使用 `dotnet publish .\src\Desktop\FGAesQ.csproj -c Release` 和项目默认的 `PublishDir`。独立目录只用于构建验证或保存回滚备份。
- 发布完成后检查 `app\FGAesQ.exe` 和 `app\FGAesQ.Cli.exe`。
- `models\FGAesQ.pt` 独立存放，程序更新时直接复用。运行依赖存放在 `runtime`。
- 常规发布不归档。仅在明确需要便携程序 ZIP 时添加 `-p:CreatePortableArchive=true`，压缩包输出到 `bin\Release-Archives`，模型权重单独提供。

## 后台操作

- 本机数据集测试、状态检查、构建和发布默认在后台执行。测试和检查优先使用 `FGAesQ.cmd`、`app\FGAesQ.Cli.exe`、日志及 `.fgaesq.json`，并在对话中展示结果。
- 桌面版启动和前台窗口操作仅用于用户明确要求的界面演示或交互测试。

# FGAesQ 照片排序

[English](README.md)

双击 **Open FGAesQ.cmd** 或运行 **app\FGAesQ.exe**。移动时请保留整合包内的目录结构。推理在本机执行。

- **同组比较**使用 FGAesQ 官方的逐对比较预处理和分数汇总。在文件夹导入中，每个含有照片的目录单独成组，包括子目录。组里只有一张照片时使用独立评分。
- **独立评分**为每张照片单独打分，再统一按分数排序，适合题材混杂或照片数量较多的目录。同组比较对 100 张照片需要执行 4,950 次。
- 选中列表项后可预览或打开原图。评分完成后可导出 UTF-8 CSV。
- 评分完成后，程序在同一星级内查找相似照片，并使用 FGAesQ 逐对比较组内照片。复核窗口一次显示最多六张，较大的组可向下滚动。卡片显示星级和以同组相对质量着色的 AI 分数。左键点击卡片切换保留，右键或放大镜打开独立窗口。在照片上用滚轮缩放，按住 Shift 则滚动本组照片。右下角的「复原」可恢复默认缩放。未勾选任何照片时，「已决定好」需要点击两次才会保存。
- 程序会在导入的文件夹及所选照片所在的目录创建 `.fgaesq.json`，记录评分设置、评分结果、相似分组和保留选择。重新导入同一批未改动的照片即可恢复结果。点击 **复核相似照片** 可重新打开弹窗或重试中断的相似分析。
- 排序完成后，点击 **写入照片分级**。程序将本次所有有效分数的范围等宽分成五档，写入 1–5 星，0 星留作未处理。只有一张或所有分数相同时写入 3 星。
- JPEG 和 TIFF 的星级可在 Windows 资源管理器的「分级」列查看。PNG 和 WebP 写入 XMP 星级，可在兼容的照片管理软件中查看。BMP 会跳过。
- 支持 JPEG、PNG、WebP、BMP、TIFF。预览和评分都读取 EXIF 方向，评分时长边限制为 2,048 像素。

设备可选自动、强制 GPU 或仅 CPU。排序会自动并行预处理照片，并将多张照片合批推理。悬停在设备标识上可查看预处理并发数和初始批次上限。输出为总体审美分。本地运行无需云账号或 API 密钥。

## Windows 命令行

在 CMD 中运行 `FGAesQ.cmd`，也可直接运行 `app\FGAesQ.Cli.exe`。命令行在后台完成操作，与桌面版共用 `.fgaesq.json`。在源码目录进行 Release 构建后也可使用 `FGAesQ.cmd`。

```bat
FGAesQ.cmd score "D:\照片\旅行" --mode single --device auto
FGAesQ.cmd status "D:\照片\旅行" --json
FGAesQ.cmd review "D:\照片\旅行"
FGAesQ.cmd review "D:\照片\旅行" --group 1 --keep 1,2
FGAesQ.cmd export "D:\照片\旅行" --output "D:\照片\排序.csv"
FGAesQ.cmd write-ratings "D:\照片\旅行"
```

- 可指定一个或多个文件夹，也可指定多张照片文件。后续命令使用相同的输入范围。`score` 会复用已保存的评分并补跑相似分析，使用 `--rescore` 可重新评分和生成待复核组。
- `review` 显示候选照片的编号、路径、AI 名次和已保存选择。`--keep` 保存指定组里要保留的照片编号，`--keep none` 将该组标记为已复核且全部不保留。`write-ratings` 会修改原片的星级元数据，`export` 需要尚不存在的输出文件。
- `--json` 将结果写入标准输出，进度与错误写入标准错误。退出码 `0` 表示成功，`1` 表示操作失败，`2` 表示参数无效，`130` 表示评分中途取消。在另一个批处理文件中请使用 `call FGAesQ.cmd`。

## 模型来源与打包

- FGAesQ 官方[推理代码](https://github.com/yzc-ippl/FG-IAA/tree/b41a5392800bc5f6c08b0d232192cbd03e49a6fe)和[模型权重](https://huggingface.co/yzc002/FGAesQ/tree/75df5481b05bf6d086df017aa2fb04be00aa39f9)。
- 权重的 SHA-256 为 `7249cd7066aae7067258cc28d13fef1a369693e557c2fd9ac172edfaebd1af65`。桌面程序直接从该权重初始化其中的 CLIP 模型。
- 重新打包时，请在 `runtime\exiftool` 放入 [ExifTool Windows 版](https://exiftool.org/)的 `exiftool.exe` 和 `exiftool_files`，并保留附带的许可证。运行时和模型文件就位后，在项目根目录运行 `dotnet publish .\src\Desktop\FGAesQ.csproj -c Release`。
- 每次发布都使用默认发布目录 `app`，原地覆盖已安装的旧版。启动脚本使用这个安装目录，发布命令会将便携 ZIP 输出到 `bin\Release-Archives`。

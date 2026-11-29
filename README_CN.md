# FGAesQ 照片排序

[English](README.md)

双击 **Open FGAesQ.cmd** 或运行 **app\FGAesQ.exe**。移动时请保留整合包内的目录结构。推理在本机执行。

- **同组比较**使用 FGAesQ 官方的逐对比较预处理和分数汇总。在文件夹导入中，每个含有照片的目录单独成组，包括子目录。组里只有一张照片时使用独立评分。
- **独立评分**为每张照片单独打分，再统一按分数排序，适合题材混杂或照片数量较多的目录。同组比较对 100 张照片需要执行 4,950 次。
- 选中列表项后可预览或打开原图。评分完成后可导出 UTF-8 CSV。
- 评分完成后，程序在同一星级内查找相似照片，并使用 FGAesQ 逐对比较组内照片。所有组分析完毕后会打开复核弹窗，显示并排预览和 AI 组内名次。每组可勾选并保存一张或多张照片，主列表会显示你的保留选择，原片仍留在原位。
- 程序会在导入的文件夹及所选照片所在的目录创建 `.fgaesq.json`，记录评分设置、评分结果、相似分组和保留选择。重新导入同一批未改动的照片即可恢复结果。点击 **复核相似照片** 可重新打开弹窗或重试中断的相似分析。
- 排序完成后，点击 **写入照片分级**。程序将本次所有有效分数的范围等宽分成五档，写入 1–5 星，0 星留作未处理。只有一张或所有分数相同时写入 3 星。
- JPEG 和 TIFF 的星级可在 Windows 资源管理器的「分级」列查看。PNG 和 WebP 写入 XMP 星级，可在兼容的照片管理软件中查看。BMP 会跳过。
- 支持 JPEG、PNG、WebP、BMP、TIFF。预览和评分都读取 EXIF 方向，评分时长边限制为 2,048 像素。

设备可选自动、强制 GPU 或仅 CPU。排序会自动并行预处理照片，并将多张照片合批推理。悬停在设备标识上可查看预处理并发数和初始批次上限。输出为总体审美分。本地运行无需云账号或 API 密钥。

## 模型来源与打包

- FGAesQ 官方[推理代码](https://github.com/yzc-ippl/FG-IAA/tree/b41a5392800bc5f6c08b0d232192cbd03e49a6fe)和[模型权重](https://huggingface.co/yzc002/FGAesQ/tree/75df5481b05bf6d086df017aa2fb04be00aa39f9)。
- 权重的 SHA-256 为 `7249cd7066aae7067258cc28d13fef1a369693e557c2fd9ac172edfaebd1af65`。桌面程序直接从该权重初始化其中的 CLIP 模型。
- 重新打包时，请在 `runtime\exiftool` 放入 [ExifTool Windows 版](https://exiftool.org/)的 `exiftool.exe` 和 `exiftool_files`，并保留附带的许可证。运行时和模型文件就位后，在本目录运行 `dotnet publish .\src\Desktop\FGAesQ.csproj -c Release`。便携 ZIP 输出至 `bin\Release-Archives`。

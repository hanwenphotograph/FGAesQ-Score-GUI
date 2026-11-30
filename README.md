# FGAesQ Photo Ranker

[简体中文](README_CN.md)

Double-click **Open FGAesQ.cmd** or run **app\FGAesQ.exe**. Keep the package directories together. Inference runs locally.

- **Compare within groups** pairs every photo with the other photos in its group using the official FGAesQ series preprocessing and score aggregation. A folder import treats each directory containing photos as a group, including nested folders. A group containing a single photo uses the single-image mode.
- **Score individually** gives each imported photo its own aesthetic score and combines the results into one ranking. It works better for a mixed folder and scales linearly. Each scoring pass compares 4,950 pairs in a group of 100 photos in comparison mode.
- Choose 1–10 scoring passes in the toolbar. The default is 3. Each pass samples a different set of image patches, and ranking and star ratings use the mean score. A warning icon appears next to a score with a variance of at least 0.04. Hover over it to see the variance.
- Select a photo to preview it, open the original, or export the ranking as a UTF-8 CSV from the toolbar.
- After scoring, the app groups visually similar photos across star ratings and uses FGAesQ to compare the photos in each group. Photos taken close together can match with greater changes in framing. The review window fits up to six photos and scrolls through larger groups. Each tile shows its star rating and pairwise comparison score. The score color reflects the photo's initial score percentile among all scored photos in the workspace. Left-click a tile to toggle its keep choice. Right-click it or use the magnifier to open a larger preview. The wheel scrolls the group. Use Ctrl+wheel to zoom a tile, or use the wheel in the larger preview. The reset button restores the default zoom. Saving a group with no photos selected requires a second confirmation.
- Choose **历史访问** (Recent workspaces) in the upper-left corner to reopen a recent import. The list shows workspace folder names and marks workspaces with missing or unreadable configuration files in red.
- The app creates `.fgaesq.json` in each imported folder and folder containing selected photos. It stores the scoring settings, scores, similarity groups, and review choices. Reopen the same selection with unchanged photos to restore its results. **复核相似照片** refreshes older groups using the saved scores. Groups whose membership changed show the previous keep choices for confirmation.
- After scoring, click **写入照片分级** to write 1–5 stars to each photo's metadata. The app divides the range of valid scores in the current batch into five equal intervals and reserves zero stars for unprocessed photos. A batch with one score or identical scores receives three stars.
- Reviewed groups appear in light green in the review drop-down. After scoring, **条件清理** (Conditional cleanup) filters photos by their calculated stars and review status. The default selects photos marked for discard in completed reviews. Check the matching list and choose **移入回收站** (Move to Recycle Bin) to recycle them in one batch. The remaining photos keep their scores and stars.
- Windows Explorer shows embedded JPEG and TIFF stars in its **Rating** column. PNG and WebP receive XMP ratings for compatible photo managers. BMP files are skipped.
- JPEG, PNG, WebP, BMP and TIFF are supported. The preview and scoring both honor EXIF orientation. Scoring limits images to a 2,048-pixel long edge.

The device selector offers automatic CUDA detection, forced CUDA, and CPU. Ranking automatically runs photo preprocessing in parallel and scores multiple images per inference batch. The device badge tooltip reports the number of preprocessing workers and the initial batch size limit. The output is an overall aesthetic score. The app runs without a cloud account or API key.

## Windows command line

Run `FGAesQ.cmd` from Command Prompt or call `app\FGAesQ.Cli.exe` directly. Both run without opening the desktop window and use the same `.fgaesq.json` files as the desktop app. In a source checkout, `FGAesQ.cmd` also works after a Release build.

```bat
FGAesQ.cmd score "D:\Photos\Trip" --mode single --device auto --rating-passes 3
FGAesQ.cmd status "D:\Photos\Trip" --json
FGAesQ.cmd review "D:\Photos\Trip"
FGAesQ.cmd review "D:\Photos\Trip" --group 1 --keep 1,2
FGAesQ.cmd export "D:\Photos\Trip" --output "D:\Photos\ranking.csv"
FGAesQ.cmd write-ratings "D:\Photos\Trip"
```

- Pass one or more folders, or pass individual photo files. Use the same selection for later commands. `score` reuses compatible scores and runs any unfinished or outdated similarity analysis. `--rescore` runs a fresh ranking and carries forward the saved keep choices.
- `review` lists candidate numbers, paths, AI rankings, and saved choices. `--keep` saves the listed candidate numbers from the specified group. Use `--keep none` to mark a group reviewed with no kept photos. Run `write-ratings` to update original photo metadata. `export` expects a new output file.
- `--json` writes results to standard output. Progress and errors go to standard error. Exit codes are `0` for success, `1` for an operation failure, `2` for invalid arguments, and `130` when scoring is canceled. From another batch file, use `call FGAesQ.cmd`.

## Sources and packaging

- FGAesQ upstream [inference code](https://github.com/yzc-ippl/FG-IAA/tree/b41a5392800bc5f6c08b0d232192cbd03e49a6fe) and [checkpoint](https://huggingface.co/yzc002/FGAesQ/tree/75df5481b05bf6d086df017aa2fb04be00aa39f9).
- The checkpoint SHA-256 is `7249cd7066aae7067258cc28d13fef1a369693e557c2fd9ac172edfaebd1af65`. The desktop worker initializes CLIP from the same checkpoint and needs no second model download.
- To rebuild the portable package, put `exiftool.exe` and `exiftool_files` from the [ExifTool Windows distribution](https://exiftool.org/) in `runtime\exiftool` and retain its license files. With the bundled runtime and weights in place, run `dotnet publish .\src\Desktop\FGAesQ.csproj -c Release` from the project root.
- Each release uses the default publish directory, `app`, and overwrites the installed version in place. The launchers use that installation, and the publish command writes the portable ZIP to `bin\Release-Archives`.

# FGAesQ Photo Ranker

[简体中文](README_CN.md)

Double-click **Open FGAesQ.cmd** or run **app\FGAesQ.exe**. Keep the package directories together. Inference runs locally.

- **Compare within groups** pairs every photo with the other photos in its group using the official FGAesQ series preprocessing and score aggregation. A folder import treats each directory containing photos as a group, including nested folders. A group containing a single photo uses the single-image mode.
- **Score individually** gives each imported photo its own aesthetic score and combines the results into one ranking. It works better for a mixed folder and scales linearly. A group of 100 photos in comparison mode needs 4,950 comparisons.
- Select a photo to preview it, open the original, or export the ranking as a UTF-8 CSV from the toolbar.
- After scoring, **分数写入文件名** renames originals in place, for example from XE5C0769.JPG to XE5C0769_FGAesQ-4.7180.JPG. Scoring again lets you update the existing score suffix. Files with occupied destination names are skipped.
- JPEG, PNG, WebP, BMP and TIFF are supported. The preview and scoring both honor EXIF orientation. Scoring limits images to a 2,048-pixel long edge.

The device selector offers automatic CUDA detection, forced CUDA, and CPU. Ranking automatically runs photo preprocessing in parallel and scores multiple images per inference batch. The device badge tooltip reports the number of preprocessing workers and the initial batch size limit. The output is an overall aesthetic score. The app runs without a cloud account or API key.

## Sources and packaging

- FGAesQ upstream [inference code](https://github.com/yzc-ippl/FG-IAA/tree/b41a5392800bc5f6c08b0d232192cbd03e49a6fe) and [checkpoint](https://huggingface.co/yzc002/FGAesQ/tree/75df5481b05bf6d086df017aa2fb04be00aa39f9).
- The checkpoint SHA-256 is `7249cd7066aae7067258cc28d13fef1a369693e557c2fd9ac172edfaebd1af65`. The desktop worker initializes CLIP from the same checkpoint and needs no second model download.
- With the bundled runtime and weights in place, run `dotnet publish .\src\Desktop\FGAesQ.csproj -c Release` from this directory to rebuild the Windows app and archive. The portable ZIP is written to `bin\Release-Archives`.

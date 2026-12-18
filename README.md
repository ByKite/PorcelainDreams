# 瓷梦 · 归游 (Porcelain Dreams)

碗缺了一片鱼眼，补回缺口，金缝沿裂痕亮起，青花鱼带着金线跃出釉面。鱼悬在空中时转一转碗，它会按你选的方向游回瓷里。

![立体青花游鱼跃出金缮碗面（PICO 模拟器实拍）](Guide/koi_leap.jpg)

## 怎么玩

1. **补眼起游**：进入空间后，眼前是一只缺了鱼眼的青花碗。捏住右侧瓷片拖回缺口（也可以先点瓷片、再点缺口），接缝亮起后松手。拼歪或拖出操作范围会退回原处。
2. **转碗选归向**：金缝闭合后，青花鱼会立起并跃出碗口，背上带着那道金线。鱼在空中游动时，向左或向右拖动碗身，可以改选它回釉后的朝向；不操作则保留默认方向。回釉后可拖碗赏瓷，点左签重看游鱼。
3. **六片寻纹**：点右侧「六片寻纹」，整碗六片分列两侧。观察口沿双弦纹、荷叶、水波、鱼鳍与断口形状，点一次选片，再点同一片旋转 90°，拖回缺口或点金环落片。片不对或朝向不对都会拒吸。点左签「点此撤回」可按拼合反序退片。
4. **本地续局**：完整局会自动保存已拼瓷片、转向、成品与游鱼归向，关闭重进可接着拼或继续赏瓷；点「再拼一局」开始新一轮打乱。

| 补眼开场 | 六片寻纹 | 回釉成品（左向） |
| --- | --- | --- |
| ![补眼开场](Guide/eye_shard.jpg) | ![六片寻纹](Guide/six_shards.jpg) | ![回釉成品](Guide/kintsugi_west.jpg) |

## 技术架构与实测数据

本作品基于 **Unity 6000.3.25f1** 与 **PICO SpatialAdapter 6.3.0 / PICO XR 6.3.2** 构建，以单体积窗运行于 PICO OS 6 共享空间（包名 `com.bykite.porcelaindreams`，`arm64-v8a` IL2CPP）。根目录为符合 Vibe Lab 预编译规范的 Android Gradle 工程（含 `.vibelab-prebuilt.json`），完整 C# 玩法、程序化瓷器生成与离线校验源码一并置于 `unity_src/` 目录供审阅。

- **程序化瓷片与闭水几何**（`unity_src/Assets/Editor/Kiln.cs` / `Enamel.cs` / `FishArt.cs`）：底座与六块弧面瓷片共用采样裂纹，导出 GLB 实测 7 个网格全部封闭流形（总计 16,416 面），0 破边、0 非流形边、0 翻折、12 组邻边最大缝差 `0.0 mm`。
- **九点断边贴合判定**（`unity_src/Assets/SeamFit.cs` / `KilnPuzzle.cs`）：基于 9 个对应边点检验均方根距离（≤ 12 mm）、最大偏差（≤ 20 mm）与角差（≤ 15°）。固定种子 1,000 组合成姿态离线对照中，相对 4 cm 距离阈值，错槽/翻转/倾斜/超距的误吸率从 `431/500` 降至 `0/500`，正确落位保持 `500/500`。离线测试另通过 144 组托盘姿态、96 次预览判定与 5,000 次撤回再拼检查。
- **双向回釉轮廓配准**（`unity_src/Assets/FishMotion.cs` / `unity_src/Art/bake_koi.py`）：鱼身 13 组三维分节几何与碗内青花纹饰共用原稿投影，左右两向各采样 591 个运动姿态，到解析内壁最小轴向余量 `4.01 mm / 4.09 mm`；正视轮廓交并比（RGB 阈值 8）分别为 `99.04%`（右向）与 `99.00%`（左向）。

## 代码目录

- `launcher/`、`unityLibrary/`、`shared/`、`.vibelab-prebuilt.json`：PICO Spatial Unity 导出的预编译 Android Gradle 构建工程。
- `unity_src/Assets/ReturnToGlaze.cs`：空间间接捏合、拖片、选向转碗、退片与本地存档。
- `unity_src/Assets/KilnPuzzle.cs` & `SeamFit.cs`：脱离设备可独立运行的六片拼合与九点贴合判定。
- `unity_src/Assets/FishMotion.cs`：三维青花鱼起游、悬停转碗响应与双向回釉轨迹。
- `unity_src/Assets/Editor/`：程序化器身切片（`Kiln.cs`）、青花釉色与描金（`Enamel.cs`）、分节立体鱼（`FishArt.cs`）。
- `unity_src/Core/`：离线 .NET 校验套件（可运行 `dotnet run --project unity_src/Core/Checks`）。

## 说明与限制

- 仓库内界面截图与交互验证均在 PICO Emulator 6.3 环境下完成，尚未在实体头显设备上进行实机帧率与手势延迟测量。
- 开源协议：Apache-2.0（详见 `LICENSE`）。

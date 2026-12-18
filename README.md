# Pavilion Lab｜Lite3 会展馆感知入门工程

这是一个独立的 Windows / Unity 学习工程。可以在真实展馆资产搭建的仿真场景里手动驾驶 Lite3，同时观察**同一台机载相机**给出的 RGB、线性深度、语义分割真值、可见目标框，以及机器狗在三维场景里走过的轨迹。

工程不需要原 SmartCity2026 目录、ROS、Python、SLAM、模型权重或账号服务即可运行 Demo。这里的“检测”和“分割”是**带遮挡的仿真真值基线**，不是已经接好 YOLO、SAM 或开放词汇识别。自主探索、增量语义图、CLIP 相似度和 VLM 查询属于后续任务。

## 1. 打开和操作

本地完整副本可直接打开。**GitHub 是源码版**：不包含第三方展馆、Lite3 模块、包含这些模型引用的生成场景或实跑快照。若从 GitHub 克隆，先关闭 Unity，从具有相应使用许可的 SmartCity2026 副本导入素材：

```powershell
.\Tools\Import-PavilionAssets.ps1 -SmartCityProject 'D:\Project\SmartCity2026\UnityProject'
```

脚本只读取来源工程，保留已有本地资源和 Unity `.meta`。安装对应 Unity 版本后，使用 **Pavilion Lab → Open Demo** 从准备好的展馆场景生成 Demo。没有包含已导入展馆和 Lite3 的合法副本时，克隆下来的源码不等同于能直接运行的完整工程。

1. 安装 **Unity 6000.0.84f1**（Unity 6，和迁移来源一致）。仅在需要打包 Windows Player 时安装 Windows Build Support。工程使用 **Built-in Render Pipeline**，不要转换为 URP/HDRP；语义采集依赖 Built-in 的 replacement shader。
2. Unity Hub → **Add / 添加磁盘上的项目**，选择含 `Assets`、`Packages`、`ProjectSettings` 的 `PavilionLab` 文件夹。首次导入约 2.2 GB 的供应商素材，可能较慢；建议预留至少 15 GB 给项目、编辑器缓存和打包临时数据。首开可能需要联网下载 Unity 包。
3. 双击 `Assets/PavilionLab/PavilionDemo.unity`，或选菜单 **Pavilion Lab → Open Demo**。按 **Play**，点击 **Game** 视图使其取得键盘焦点。建议 Game 视图使用 16:10 或 16:9，窗口至少 1280×720。
4. 默认站立，朝会展馆中央走廊。可先向前走几米，再转向两侧的展台和座椅。左侧是独立跟拍视角，右侧三张图是机器狗第一视角。相机看不到的物体不应在这一帧出现框或实例像素。

| 操作 | 按键 |
|---|---|
| 前进／后退／左右平移 | `W` / `S` / `A` / `D` |
| 左转／右转 | `Q` / `E` |
| 站立／趴下 | `Space` |
| 回出生点并清除显示轨迹 | `R` |
| 导出一组同步数据和当前轨迹 | `F9` |

青线表示已经走过的路径，不是建议路线；右下显示机器人在 Unity 世界中的三轴位置。深度预览仅用于读图，浅色较近，蓝色较远；深色空白表示无有效回波。极小可见目标的框可能只出现在导出的数据里，界面会隐藏过小的框和标签以减少杂乱。

## 2. 感知读数的来源与限制

- **素材来源**：展馆取自 SmartCity2026 中已经导入并整理过地板碰撞的 `Conference - exhibition pavilion and stands`，没有重复导入 `.unitypackage`。Lite3 保留原有仿真运动模块：刚体、足端支撑、IK、站趴和键盘控制。主层地面约为 `Y=0.40 m`，起点 `(47, 0.88, 1)`，朝 `+X`；不把楼梯、夹层作为 Demo 的验收范围。
- **采集**：一台机载相机以约 5 Hz 输出 320×180 的 RGB 和同分辨率几何缓冲。用同一帧姿态和内参产生 RGB、前向深度、类别与实例 ID。**RGB 可见至 120 m；深度和真值标注只在 0.03–15 m 有效**。因此远处模型可以出现在 RGB 中，但不会被当作有深度或有真值实例的观测。相机不渲染机器狗自身；跟拍画面与真值采集相互独立。
- **标注**：沿用 SmartCity 的对象名称规则和替换材质思路，从模型名推导展品、座椅、桌子、展台/展板、玻璃、地面和建筑。不是穷尽式人工标注；未知物体可保留深度而没有类别。玻璃按传感器替换规则作为表面参与深度和遮挡，不模拟真实 RGB-D 的透射或反射。特殊写法的材质可能没有替换通道。
- **目标框**：由 `instances` 中当前可见的像素聚合，最少 12 个像素才输出。完全遮住的对象不出框，部分遮住的对象只按可见区域求框。不使用 Unity 的完整物体包围盒。默认实例是被命名规则命中的渲染部件；具有多个网格且需要统一 ID 时，在对象根节点挂 `SemanticLabel`，配置类别和显示名，子渲染部件共享该实例。ID 在同一次运行内稳定，不应当作跨不同场景版本的长期数据库主键。
- **授权**：展馆及 Lite3 模型沿用各自原有许可；复制到本地学习副本不代表可以公开上传或再分发。分享给其他人前先确认相应素材许可；如不允许分发，只分享新增脚本和接入说明，让使用者自行导入有权使用的素材。

## 3. 数据接口和导出格式

在 Unity 运行时订阅 `PavilionDemo.FrameReady`，或读取 `LatestFrame`。`RgbdFrame` 的数组每帧新建，消费者应视为只读。`PavilionDemo.Robot` 提供 `RobotPlatform`；切换程序控制时先关闭手动输入，然后通过 `SetControlInput(forward, right, rotate)` 下达 `[-1, 1]` 指令，退出时调用 `StopControl()`。

按 `F9` 的快照在 `Application.persistentDataPath/Captures/` 下以日期时间命名，实际路径会打印在 Unity Console。Windows 默认数据目录通常是 `%USERPROFILE%\AppData\LocalLow\PavilionLab\Pavilion Lab`。自动化测试可另外指定输出目录。

| 文件 | 格式、坐标或用途 |
|---|---|
| `rgb.png` | 标准 RGB PNG；常见图像库解码后的第 0 行在顶部。运行时 `RgbdFrame.rgb` 是连续 RGB24，按底行开始。 |
| `depth_mm.u16` | 320×180，无头，小端 `uint16`；底行开始；0 是无效，非 0 是光轴方向深度，单位 mm，不是欧氏测距。 |
| `classes.u8` / `instances.u16` | 同分辨率、同底行起点；类别为 `uint8`，实例为小端 `uint16`；0 表示无标签或无对象实例。 |
| `semantic.png` / `depth_preview.png` | 供观察的调色图，不用于计算或读取真实深度。 |
| `frame.json` | 帧编号、仿真秒、`fx/fy/cx/cy`、相机及机器人世界位置与四元数、类别顺序、可见框。`farMetres` 是几何量程，`rgbFarMetres` 是 RGB 远裁剪。框原点在左下，`x/y/width/height` 单位为像素；接入常见顶行图像库时 `top = height_image - (y + height_box)`。 |
| `trajectory.csv` | 世界位姿样本，累计移动约 0.12 m 后追加；每行有仿真秒、米制位置和 `qx,qy,qz,qw`，不是每相机帧一行。 |

坐标约定：Unity 相机局部 `+X` 向右、`+Y` 向上、`+Z` 向前。用左下原点的整数像素 `(x,y)`，取像素中心 `(x+0.5,y+0.5)`。前向深度为 `z` 米时，局部点为 `((x+0.5-cx)*z/fx, (y+0.5-cy)*z/fy, z)`，再用相机四元数旋转并加世界位置；也可直接调用 `RgbdFrame.TryUnproject`。不要用机器人根节点位姿代替相机位姿。

本地完整副本的 `ExampleCapture/` 附有一组 Windows Player 实跑快照，可在不启动 Unity 的情况下先测试读取、反投影或模型接入；该目录不上传 GitHub。

## 4. 代码入口与验证

| 入口 | 职责 |
|---|---|
| `Assets/PavilionLab/PavilionDemo.unity` | 唯一的入门 Demo 场景，含展馆、Lite3、跟拍相机和控制台。 |
| `Assets/PavilionLab/SemanticLabel.cs` | 类别表、名字规则、实例 ID 与手动覆盖标注。 |
| `Assets/PavilionLab/RgbdCapture.cs` | 同步感知、可见框、像素反投影和可订阅帧数据。 |
| `Assets/PavilionLab/PavilionDemo.cs` | 键盘环境、机载显示、轨迹与 F9 快照；也包含短程实走验证。 |
| `Assets/PavilionLab/Editor/PavilionLabProject.cs` | 独立 Demo 生成和 Windows Player 构建入口。 |
| `NEXT_AGENT.md` | 交给后续 agent 的完整提示词。 |

手动验收：开场深度与语义不是黑屏；转向时 RGB、语义边缘与框一致；走几步后青线增长，不穿过障碍；按 `F9` 检查导出文件；按 `R` 重置位置和青线。`Space` 进入趴下时移动指令不会生效。

可选的 Windows 自动验收（PowerShell，先替换 Unity 路径；关闭正在打开此项目的编辑器）：

```powershell
$project = (Get-Location).Path
$unity = 'C:\path\to\6000.0.84f1\Editor\Unity.exe'
$env:PAVILION_BUILD_OUTPUT = Join-Path $project 'Builds\Windows'
& $unity -batchmode -nographics -quit -projectPath "$project" `
  -executeMethod PavilionLab.Editor.PavilionLabProject.BuildWindows `
  -logFile "$project\unity-build.log"
```

构建完成后，用独立输出目录启动短程验证。必须保留图形设备，**不要**给 Player 传 `-nographics`：

```powershell
$smoke = Join-Path $env:PAVILION_BUILD_OUTPUT 'Smoke'
& "$env:PAVILION_BUILD_OUTPUT\PavilionLab.exe" -batchmode -force-d3d11 `
  -screen-width 1440 -screen-height 900 -pavilionSmoke "$smoke" `
  -logFile "$env:PAVILION_BUILD_OUTPUT\player.log"
```

验证会命令同一个 Lite3 接口直行，输出前后两份快照、`result.txt` 和由 Player 离屏渲染的跟拍图 `chase.png`，不用从隐藏窗口抓桌面画面。这不是自主探索，也不代表通用避障或全部展馆已测试。日常运行不传 `-pavilionSmoke`，使用手动模式。

**本机结果**：Unity 6000.0.84f1 / Windows x64 / D3D11 构建和实跑通过。Lite3 位移 2.744 m、记录 21 个轨迹点、输出 23 帧；结束样本有 21 个可见框和 82.5% 的有效深度像素。逐框核对了可见实例像素和坐标，地面反投影高度中位数为 0.401 m。外层地面 `SM_ground` 保留了一条原资产的超长碰撞三角形警告；本次只验证主廊，未逐键测试键盘和全馆通行。随附的预览图由真实跟拍渲染和同步传感器数据拼成，不是隐藏窗口的整屏截图。

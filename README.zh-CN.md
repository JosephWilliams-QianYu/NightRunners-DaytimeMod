# Night Runners 白天模式（ChenQianyu.NRDay）

把 **NIGHT-RUNNERS PRIVATE ALPHA** 变成白天开车的运行时 BepInEx 插件。
**不修改任何游戏本体文件**，全部内容运行时生成，随时可以一键关掉恢复原样。

> 状态：可玩原型。光照 / 天空 / 反射都能在游戏里现场调；地图的烘焙光照本身是夜景，见「已知限制」。

## 为什么这样做

游戏的天空是 **AzureSky**，但它的时钟和 profile 都被锁死在夜间美术上：实测把
`timeController.timeline` 或游戏内时钟改到 12:00，画面完全不变（游戏每帧重写天空）。
而且这版构建**剥离了 Unity 内置的 skybox shader**，`Shader.Find("Skybox/Procedural")` 返回 `null`。

所以本模组用了和雨天模组闪电一样的思路——**运行时创建一个真实的 `Light`**——但让它常亮当太阳，
再用「跟随相机的穹顶 + 运行时生成的渐变贴图 + 程序化云层」把天空换掉。

## 实现分层

| 层 | 做法 |
|---|---|
| 太阳 | 实时方向光，高度角 38/48/58/70°，暖白，软阴影 |
| 天空 | 反向球体穹顶（r = 2500 m），运行时生成渐变：天顶深蓝 → 地平线浅蓝 |
| 云 | 第二层穹顶（r = 2400 m），四阶值噪声 alpha，UV 缓慢漂移 |
| 环境光 | Trilight：天蓝 / 中性 / 暖地，强度可调 |
| 雾 | 指数平方，浅蓝薄雾 |
| 反射 | `RenderSettings.reflectionIntensity` 固定 0.50 + 车身探针自己的 `intensity` |
| 夜间灯光 | 白天模式下所有非方向光压到 12% |
| 还原 | skybox / 环境光 / 雾 / 反射 / 太阳 / 各灯强度都会快照并还原 |

## 安装

1. 先给游戏装好 **BepInEx 6（IL2CPP, x64）**（联机模组自带的那套就行）
2. 把 `ChenQianyu.NRDay.dll` 放进 `BepInEx\plugins\`
3. 启动游戏，进入驾驶场景，按 **F3**

卸载：删掉 DLL（以及 `BepInEx\config\chenqianyu.nrday.cfg`）即可。

## 按键

| 键 | 作用 |
|---|---|
| `F3` | 白天模式 开 / 关 |
| `F4` | 太阳高度角：38 → 48 → 58 → 70 |
| `O` | 显示 / 隐藏调参面板 |
| `PageUp` / `PageDown` | 选行 |
| `Delete` / `End` | 减 / 加当前行的值 |
| `Insert` | 把当前参数写进日志 |

七行参数（第一行是**预设**）：**预设**（晴朗 / 多云 / 阴天）· 天空亮度 · 云层浓度 · 雾密度 · 太阳强度 · 环境光 · 车漆探针

## 配置

`BepInEx\config\chenqianyu.nrday.cfg`

| 键 | 默认 | 范围 |
|---|---|---|
| `FogDensity` | 0.00200 | 0–0.004 |
| `AmbientIntensity` | 2.50 | 0–3 |
| `CarReflection` | 0.45 | 0–1.5 |
| `Preset` | Cloudy | `Overcast` 阴天 / `Clear` 晴朗 / `Cloudy` 多云 |

配置文件只在启动时读一次，之后请用游戏内面板调。

三套预设（面板第一行，选中后按 Delete/End 循环切换：晴朗 → 多云 → 阴天）：

| 预设 | 天空亮度 | 云层浓度 | 太阳强度 |
|---|---|---|---|
| 阴天 | 0.25 | 0.10 | 0.10 |
| 晴朗 | 0.50 | 0.00 | 0.45 |
| 多云 | 0.45 | 0.10 | 0.40 |

预设只改这三项，切完之后仍可以单独把天空亮度当数字调。雾密度 / 环境光 / 车漆探针不受预设影响，来自配置文件。

## 已知限制

- **烘焙光照是夜景。** 地图是 Bakery 烘的夜间烘焙，静态几何体在阴影里只能靠环境光抬亮。
  要真正匹配需要重烘焙，而那需要 Unity 工程，拿不到。
- **天空是假天穹。** 没有太阳圆盘、没有大气散射、没有昼夜变化。
- **阴影用的是游戏原本的设置**（100 m / 4 级 / VeryHigh），没有改动。强光下薄的 billboard
  植被卡片仍可能有轻微抖动，可以把 `SunIntensity` 压低或 `AmbientIntensity` 抬高来缓解。
- **室内也会被照亮。** 天穹不参与遮挡，车库里会显得过亮。
- 不碰涂装 / 车漆材质。早先版本改过车身材质，结果导致涂装丢失、换涂装崩溃，已经彻底移除。

## 从源码构建

`src/` 需要游戏的 BepInEx interop 程序集和 Roslyn `csc.dll`，不需要 Visual Studio。

```powershell
.\build.ps1 -GameDir 'D:\path\to\night-runners-private-alpha' -ToolsDir 'D:\path\to\tools'
```

`ToolsDir` 里要有 `roslyn\csc.dll` 和 `netref\`（.NET 6 参考程序集）。
产物：`build\ChenQianyu.NRDay.dll`。

## 兼容性

在 **NIGHT-RUNNERS PRIVATE ALPHA 3.2.8**（Unity 6000.6.6f1 / IL2CPP / BepInEx 6.0.0-be.791）上测试。
其它版本可能能用，但 interop 必须重新生成，通常意味着要重新编译。

## 许可

MIT，见 [LICENSE](LICENSE)。

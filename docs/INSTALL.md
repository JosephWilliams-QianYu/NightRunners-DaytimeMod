# 安装

1. 确认游戏根目录下已有 BepInEx 6（IL2CPP）：

```
NIGHT-RUNNERS PRIVATE ALPHA.exe
winhttp.dll
doorstop_config.ini
BepInEx\
  core\
  interop\
  plugins\
```

2. 把 `ChenQianyu.NRDay.dll` 复制到 `BepInEx\plugins\`
3. 启动游戏 → 进入任意驾驶场景 → 按 `F3`

## 卸载

删除 `BepInEx\plugins\ChenQianyu.NRDay.dll`
以及（可选）`BepInEx\config\chenqianyu.nrday.cfg`。

## 注意

- 只支持 x64 + IL2CPP 的 BepInEx 6，BepInEx 5 / Mono 版本不可用
- 本模组不写任何存档数据，开关只影响渲染
- 与联机模组（NRMP）共存没有问题：只改本地渲染状态，不同步给其他玩家

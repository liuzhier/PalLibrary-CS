# PalLibrary-CS

原版 **PALOLD.DLL**（仙剑奇侠传 Win95 平台层）的 C# 重实现。

- 目标框架：**.NET 11**
- 支持 **Native AOT** 发布为原生共享库
- 公开 API 注释含中文 **【作用】/ 参数 /【返回值】**
- API 索引见 [docs/API.md](docs/API.md)

## 结构

```
src/PalLib/
  Api/        # 导出入口（对应原版 DLL 导出）
  Video/      # 屏幕、调色板、RLE、精灵绘制
  Data/       # MKF 解压、档案
  Input/      # 键盘状态机
  Media/      # DirectSound → SDL3 音频
  Platform/   # 定时器、驱动器、MCI
  World/      # 地图几何、精灵树
```

## 构建

```bash
dotnet build -c Release
dotnet test tests/PalLibrary.Tests -c Release
# 含零售 FIRE.MKF chunk19 抽出的 unpak 对照夹具（Fixtures/fire_chunk19.bin）
# 若本机有完整游戏数据，可将 PAL_GAME_PATH 指到目录以跑 PalArchive 集成测
dotnet publish -c Release -o publish/managed

# Native AOT
dotnet publish -c Release -r linux-x64 -p:PublishAot=true -o publish/aot-linux-x64
dotnet publish -c Release -r win-x64   -p:PublishAot=true -o publish/aot-win-x64
```

## 依赖

- [SDL3-CS](https://www.nuget.org/packages/SDL3-CS) 3.4.20

## 许可

见 [LICENSE](LICENSE)。

# PalLib API 索引

对应原版 **PALOLD.DLL** 导出与内部实现。公开入口在 `PalApi` / `DebugApi`。


## Api

| 名称 | 返回 | 说明 |
|------|------|------|
| `InitCD` | `int` | 【作用】初始化 CD-ROM / CD 音轨设备（InitCD @ 0x10001B6D）。 |
| `PlayAvi` | `int` | — |
| `DebugApi` | `class` | — |
| `HoldKey` | `void` | 【作用】模拟按住某个 DIK_* 扫描码若干毫秒，便于自动化走菜单。 |
| `DescribeScreen` | `string` | 【作用】生成后缓冲一行文字描述：使用了多少种调色板索引、前几项颜色。 |
| `SaveScreenRaw` | `bool` | 【作用】将 320×200 后缓冲以原始调色板索引字节写出。 |
| `SaveScreenBmp` | `bool` | 【作用】将 320×200 后缓冲写为 24 位 BMP。 |
| `InitInput` | `int` | — |
| `ShutDownInput` | `void` | 【作用】关闭输入设备（ShutDownInput @ 0x10002248）。 |
| `ReadKey` | `void` | 【作用】轮询键盘并更新调用方的 256 字节状态机数组（ReadKey @ 0x100022B1）。 |
| `CKey` | `short` | 【作用】读取一次键状态并返回第一个“刚按下”的游戏键码（CKey @ 0x1000236E）。 |
| `GetKeyDefine` | `void` | 【作用】从 PAL.INI 读取 4 字节键定义（GetKeyDefine @ 0x10002AB7）。 |
| `message_box` | `int` | 【作用】模态消息框，对应原版 VB4 MsgBox 的致命路径报告。 |
| `paksize` | `int` | 【作用】读取 MKF 块解压后大小的一半（WORD 数）（paksize @ 0x100014FB）。 |
| `arrayptr` | `int` | 【作用】恒等函数（arrayptr @ 0x10002D21）。 |
| `clsmen` | `int` | 【作用】按原版舍入规则清零缓冲（clsmen @ 0x10002D07）。 |
| `copymen` | `void` | 【作用】按原版顺序拷贝内存（copymen @ 0x10002D05）。 |
| `cvlong` | `int` | 【作用】将 16 位值写入 32 位 Long（cvlong @ 0x10004179）。 |
| `StopApp` | `uint` | 【作用】应用暂停/恢复钩子（StopApp @ 0x10002A5B）。 |
| `DllEntryPoint` | `int` | 【作用】DLL 入口点桩（DllEntryPoint）。 |
| `unpak` | `int` | — |
| `unpak` | `int` | 【作用】托管安全重载：供 PAL_CS_PORT 等托管调用方使用。 |
| `InitDSound` | `int` | — |
| `ShutdownDSound` | `int` | 【作用】关闭 DirectSound 子系统（ShutdownDSound @ 0x1000151E）。 |
| `LoadDSound` | `int` | 【作用】从音效库加载指定槽位的 WAV（LoadDSound @ 0x1000173F）。 |
| `PlayDSound` | `byte` | 【作用】播放指定槽位音效（PlayDSound @ 0x10001A0F）。 |
| `FlushDSound` | `int` | 【作用】释放所有非循环音效缓冲（FlushDSound @ 0x10001AD8）。 |
| `putp` | `int` | — |
| `vwindow` | `void` | 【作用】设置精灵绘制裁剪视口（vwindow @ 0x10002D28）。 |
| `DrawString` | `void` | — |
| `DrawString` | `void` | 【作用】在屏幕或指定缓冲绘制 ANSI 字符串（DrawString @ 0x1000262E）。 |
| `settimer` | `void` | 【作用】启动 10 ms 定时器（settimer @ 0x100025DA）。 |
| `killtimer` | `void` | 【作用】停止定时器（killtimer @ 0x1000260A）。 |
| `TimerProc` | `void` | 【作用】定时器回调入口（TimerProc @ 0x1000243B）。 |
| `delay1` | `void` | 【作用】清零帧计数并等待至少 frames 个 tick（delay1 @ 0x100023E3）。 |
| `wtime` | `void` | 【作用】等待帧计数达到 frames 后清零（wtime @ 0x1000240F）。 |
| `FrameCounter` | `int` | 【作用】读取当前帧计数器（对应原版 dword_1000C058）。 |
| `SetMode` | `int` | 【作用】初始化 320×200×8 显示模式（SetMode @ 0x1000130F）。 |
| `ResetMode` | `void` | 【作用】释放显示模式与表面（ResetMode @ 0x10001394）。 |
| `ClrScr` | `void` | 【作用】清屏占位（ClrScr @ 0x100013CB）。 |
| `QuitRequested` | `bool` | 【作用】查询用户是否关闭了 SDL 窗口（对应 VB DoEvents 可观测的退出意图）。 |
| `DoEvents` | `void` | 【作用】泵送挂起窗口事件、不绘制（供宿主游戏循环调用）。 |
| `intpate` | `int` | 【作用】将 768 字节 6 位 RGB 装入 256 项调色板（intpate @ 0x100013D6）。 |
| `corpate` | `short` | 【作用】将表中某一项的 3 字节颜色复制到全部 256 项（corpate @ 0x10003126）。 |
| `fupate` | `int` | — |
| `fupate` | `void` | 【作用】fupate 的 VB4 Long 地址重载（第三参为 int）。 |
| `cvpate` | `sbyte` | 【作用】将 dest 各字节向 src 对应值逼近一步（调色板淡入/淡出，cvpate @ 0x100030C6）。 |
| `expate` | `short` | — |
| `expate` | `short` | 【作用】expate 的 int 参数便捷重载。 |
| `pushscr` | `void` | 【作用】将后缓冲整帧拷贝到 dest（pushscr @ 0x10002F9B 一带）。 |
| `popscr` | `void` | 【作用】将 src 整帧写回后缓冲并 Present（popscr）。 |
| `popscrb` | `int` | 【作用】就地淡入/淡出一帧的低半字节（popscrb @ 0x10002FE3）。 |
| `popscr6` | `void` | 【作用】每隔 6 字节恢复一像素（溶解/擦除步进，popscr6 @ 0x10003FC9）。 |
| `popscr6a` | `void` | 【作用】同 popscr6，但限制步进次数（popscr6a @ 0x10004009）。 |
| `rblk` | `void` | 【作用】填充包含端点的矩形：保留像素低 nibble，高 nibble 替换为 color（rblk @ 0x10003 |

## Data

| 名称 | 返回 | 说明 |
|------|------|------|
| `Reset` | `void` | — |
| `DecodeSymbol` | `ushort` | — |
| `Unpak` | `int` | — |
| `Unpak` | `int` | — |
| `IsCompressedArchive` | `bool` | — |
| `Open` | `PalArchive` | — |
| `FromBytes` | `PalArchive` | — |
| `FromBytes` | `PalArchive` | — |
| `ExtfDirection` | `byte[]` | — |
| `MatchDistanceHigh` | `byte[]` | — |
| `MatchDistanceShift` | `byte[]` | — |
| `HuffmanModel` | `ushort[]` | — |
| `HuffmanLeafOffsets` | `ushort[]` | — |

## Input

| 名称 | 返回 | 说明 |
|------|------|------|
| `Raw` | `byte[]` | 【作用】当前 256 键 DIK 状态（byte_10010590），0x80=按下。</summary> |
| `Forced` | `byte[]` | 【作用】自动化测试强制按下的扫描码（DebugApi.HoldKey）；Poll 时与 SDL 状态 OR。 |
| `InputCreated` | `bool` | 【作用】InitInput 是否已创建 IDirectInput 对象（dword_1000C04C）。</summar |
| `DeviceCreated` | `bool` | 【作用】InitInput 是否已创建键盘设备（dword_1000C050）。</summary> |
| `KeyMap` | `byte[]` | 【作用】CKey 遍历的键映射项数（0x1B）。</summary> |
| `Poll` | `void` | — |

## Media

| 名称 | 返回 | 说明 |
|------|------|------|
| `BankPath` | `string` | — |
| `Initialized` | `bool` | — |
| `LoadedCount` | `int` | — |
| `Init` | `int` | — |
| `Shutdown` | `void` | — |
| `Load` | `int` | — |
| `Play` | `byte` | — |
| `Flush` | `void` | — |
| `IsPlaying` | `bool` | — |

## Platform

| 名称 | 返回 | 说明 |
|------|------|------|
| `Frames` | `int` | 【作用】当前帧计数（线程安全读写）。</summary> |
| `AviPlaying` | `bool` | 【作用】是否正在播放 AVI（dword_1000C068，见 PlayAvi）。</summary> |
| `AviStarted` | `int` | 【作用】AVI 可中断状态（dword_1000C06C）。PlayAvi 可中断存 -1、否则 0； |
| `Active` | `bool` | 【作用】多媒体定时器是否正在运行。</summary> |
| `Start` | `void` | 【作用】启动 10 ms 周期定时器（settimer @ 0x100025DA）。 |
| `Stop` | `void` | 【作用】停止定时器（killtimer @ 0x1000260A）。 |
| `Tick` | `void` | 【作用】定时器回调体（TimerProc @ 0x1000243B）：帧计数、色环、AVI 轮询。</summary> |
| `PollAviStatus` | `void` | 【作用】约每秒一次的 MCI 状态轮询：started 0→1；非 playing 则结束影片。 |
| `GetDriveTypeOf` | `uint` | 【作用】查询根路径的驱动器类型（GetDriveTypeA("X:\\")）。 |
| `SendString` | `string` | 【作用】发送 MCI 命令并取回字符串结果（mciSendStringA(command, buffer, return |
| `SendCommand` | `int` | 【作用】发送无返回缓冲的 MCI 命令（PlayAvi 所用形式：mciSendStringA(command, 0,  |

## Video

| 名称 | 返回 | 说明 |
|------|------|------|
| `IsOpen` | `bool` | — |
| `WindowHandle` | `IntPtr` | — |
| `CloseRequested` | `bool` | — |
| `Width` | `int` | — |
| `Height` | `int` | — |
| `Open` | `int` | — |
| `SetDisplayMode` | `int` | — |
| `FitScreen` | `void` | — |
| `Close` | `void` | — |
| `Present` | `void` | — |
| `PumpEvents` | `void` | — |
| `rngput` | `int` | 【作用】rngput @ 0x1000404F.  Decodes a run-length command strea |
| `nipwseg` | `int` | — |
| `nipwa` | `int` | 【作用】nipwa @ 0x10003907: lay a chunk list out as consecutive  |
| `nipwb` | `int` | — |
| `Offset` | `short[]` | — |
| `Negative` | `short[]` | — |
| `Phase` | `int` | — |
| `Enabled` | `bool` | — |
| `WrapTop` | `short` | — |
| `WrapBottom` | `short` | — |
| `Freeze` | `void` | — |
| `WrapRows` | `void` | — |
| `rripa` | `int` | 【作用】rripa @ 0x10003E18: rebuild the 16-step ripple table wit |
| `rripafreeze` | `void` | — |
| `adpic` | `short` | 【作用】adpic @ 0x10003F8D: for <paramref name="count"/> steps w |
| `adpic0` | `short` | — |
| `getbin` | `IntPtr` | — |
| `Primary` | `Surface` | — |
| `Back` | `Surface` | — |
| `Line` | `Surface` | — |
| `Palette` | `Palette` | — |
| `ModeIndex` | `int` | — |
| `Initialized` | `bool` | — |
| `Create` | `int` | — |
| `ReleaseSurfaces` | `void` | — |
| `Release` | `void` | — |
| `Present` | `void` | — |
| `Present` | `void` | — |
| `WaitForVerticalBlank` | `void` | — |
| `Lock` | `IntPtr` | — |
| `Unlock` | `void` | — |
| `BlitLineTo` | `void` | — |
| `ViewTop` | `int` | — |
| `ViewBottom` | `int` | — |
| `ViewLeft` | `int` | — |
| `ViewRight` | `int` | — |
| `ClipTop` | `int` | — |
| `ClipBottom` | `int` | — |
| `ClipLeft` | `int` | — |
| `ClipRight` | `int` | — |
| `SetWindow` | `void` | — |
| `Put` | `int` | — |
| `Draw` | `void` | — |

## World

| 名称 | 返回 | 说明 |
|------|------|------|
| `exmyll` | `short` | — |
| `exrij` | `short` | 【作用】exrij @ 0x10003278: convert pixel coordinates into a cel |
| `exgm1` | `short` | 【作用】exgm1 @ 0x100031A5: read the u16 map cell at (x,y) after |
| `exgm2` | `short` | 【作用】exgm2 @ 0x10003210: find the first of <paramref name="co |
| `exgop` | `short` | — |
| `exbb` | `short` | 【作用】exbb @ 0x10003363: depth test.  Writes bit 1/2 into the  |
| `extf` | `short` | 【作用】extf @ 0x100037E0: direction index from the two slopes,  |
| `ffxy` | `short` | — |
| `rhrff` | `short` | — |
| `vmap` | `int` | — |
| `exmap` | `byte` | 【作用】exmap @ 0x100033F2: turn the 0x4000-byte mask into sprit |
| `ByteCount` | `int` | — |
| `ResetNodes` | `void` | — |
| `CanWrite` | `bool` | — |
| `Length` | `ushort` | — |
| `SetLength` | `void` | — |
| `Data` | `IntPtr` | — |
| `SetData` | `void` | — |
| `Next` | `IntPtr` | — |
| `SetNext` | `void` | — |
| `RequestSprite` | `IntPtr` | 【作用】The sprite pointer of a request record.  A request reuse |
| `SortRequests` | `void` | 【作用】sub_1000361D: the request list sorted ascending by its y |
| `addtre` | `IntPtr` | 【作用】addtre @ 0x10003574: append one request {x, y, w, sprite |
| `cleartre` | `void` | — |
| `ntre` | `int` | — |
| `clripna` | `short` | — |
| `putipna` | `short` | — |

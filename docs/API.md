# PalLib API 索引

对应原版 **PALOLD.DLL**。公开入口在 `PalApi` / `DebugApi`。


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
| `unpak` | `int` | 【作用】解压 MKF 压缩块（unpak @ 0x10002B1C）。 |
| `unpak` | `int` | 【作用】托管安全重载：供 PAL_CS_PORT 等托管调用方使用。 |
| `InitDSound` | `int` | 【作用】初始化 DirectSound 子系统（InitDSound @ 0x100015F8）。 |
| `ShutdownDSound` | `int` | 【作用】关闭 DirectSound 子系统（ShutdownDSound @ 0x1000151E）。 |
| `LoadDSound` | `int` | 【作用】从音效库加载指定槽位的 WAV（LoadDSound @ 0x1000173F）。 |
| `PlayDSound` | `byte` | 【作用】播放指定槽位音效（PlayDSound @ 0x10001A0F）。 |
| `FlushDSound` | `int` | 【作用】释放所有非循环音效缓冲（FlushDSound @ 0x10001AD8）。 |
| `putp` | `int` | — |
| `vwindow` | `void` | 【作用】设置精灵绘制裁剪视口（vwindow @ 0x10002D28）。 |
| `DrawString` | `void` | 【作用】在屏幕或指定缓冲绘制 ANSI 字符串（DrawString @ 0x1000262E）。 |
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
| `fupate` | `int` | 【作用】将 source 中 index 处 48 字节块重复 16 次写入 dest（fupate @ 0x100030F1）。 |
| `fupate` | `void` | 【作用】fupate 的 VB4 Long 地址重载（第三参为 int）。 |
| `cvpate` | `sbyte` | 【作用】将 dest 各字节向 src 对应值逼近一步（调色板淡入/淡出，cvpate @ 0x100030C6）。 |
| `expate` | `short` | 【作用】按系数缩放 6 位通道（expate @ 0x1000309E）。 |
| `expate` | `short` | 【作用】expate 的 int 参数便捷重载。 |
| `pushscr` | `void` | 【作用】将后缓冲整帧拷贝到 dest（pushscr @ 0x10002F9B 一带）。 |
| `popscr` | `void` | 【作用】将 src 整帧写回后缓冲并 Present（popscr）。 |
| `popscrb` | `int` | 【作用】就地淡入/淡出一帧的低半字节（popscrb @ 0x10002FE3）。 |
| `popscr6` | `void` | 【作用】每隔 6 字节恢复一像素（溶解/擦除步进，popscr6 @ 0x10003FC9）。 |
| `popscr6a` | `void` | 【作用】同 popscr6，但限制步进次数（popscr6a @ 0x10004009）。 |
| `rblk` | `void` | 【作用】填充包含端点的矩形：保留像素低 nibble，高 nibble 替换为 color（rblk @ 0x10003EC7）。 |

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
| `InputCreated` | `bool` | 【作用】InitInput 是否已创建 IDirectInput 对象（dword_1000C04C）。</summary> |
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
| `SendString` | `string` | 【作用】发送 MCI 命令并取回字符串结果（mciSendStringA(command, buffer, returnLength, 0)）。 |
| `SendCommand` | `int` | 【作用】发送无返回缓冲的 MCI 命令（PlayAvi 所用形式：mciSendStringA(command, 0, 0, 0)）。 |

## Video

| 名称 | 返回 | 说明 |
|------|------|------|
| `IsOpen` | `bool` | 【作用】Open 启动的子系统集合；Close 只关闭这些，不影响音频设备。</summary> |
| `WindowHandle` | `IntPtr` | 【作用】原生窗口句柄，供 MCI AVI（window avi handle）使用；未打开或无 Win32 窗口时为 0。 |
| `CloseRequested` | `bool` | 【作用】用户关闭窗口时置位；游戏循环轮询此标志。</summary> |
| `Width` | `int` | 【作用】用户关闭窗口时置位；游戏循环轮询此标志。</summary> |
| `Height` | `int` | 【作用】用户关闭窗口时置位；游戏循环轮询此标志。</summary> |
| `Open` | `int` | 【作用】对应 SetMode 的建窗链（DirectDrawCreate + 协作级 + 显示模式）。 |
| `SetDisplayMode` | `int` | — |
| `FitScreen` | `void` | — |
| `Close` | `void` | — |
| `Present` | `void` | — |
| `PumpEvents` | `void` | — |
| `rngput` | `int` | 【作用】解码 RLE 命令流并写入后缓冲（rngput @ 0x1000404F）。0x00/0x13 结束并 Present；0x01/0x05 为空操作。 |
| `nipwseg` | `int` | 【作用】设置后续 chunk blit 的目标缓冲覆盖（nipwseg @ 0x10003E09）。0 表示画到后缓冲。 |
| `nipwa` | `int` | 【作用】将 chunk 链表按连续行铺到后缓冲（nipwa @ 0x10003907），从 top 行起。 |
| `nipwb` | `int` | 【作用】同 nipwa 的 chunk 遍历，但对每个字节做加亮处理（nipwb @ 0x10003D28）。 |
| `Offset` | `short[]` | — |
| `Negative` | `short[]` | — |
| `Phase` | `int` | — |
| `Enabled` | `bool` | — |
| `WrapTop` | `short` | — |
| `WrapBottom` | `short` | — |
| `Freeze` | `void` | — |
| `WrapRows` | `void` | — |
| `rripa` | `int` | 【作用】按振幅重建 16 步水波偏移表（rripa @ 0x10003E18）。 |
| `rripafreeze` | `void` | 【作用】冻结水波相位（rripafreeze），停止偏移表动画。 |
| `adpic` | `short` | 【作用】按 6 字节步进混合调色板通道（adpic @ 0x10003F8D）。 |
| `adpic0` | `short` | 【作用】合并 dest 低半字节与 src 高半字节（adpic0 @ 0x10003F54）。 |
| `getbin` | `IntPtr` | 【作用】取 value 的第 bit 位写入 *output（getbin @ 0x10003081）。 |
| `Primary` | `Surface` | 【作用】320×200×8 后缓冲与调色板状态，对应原版 DirectDraw 表面集。 |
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
| `ViewTop` | `int` | 【作用】RLE 精灵绘制与裁剪视口（putp / vwindow 的实现体）。 |
| `ViewBottom` | `int` | 【作用】RLE 精灵绘制与裁剪视口（putp / vwindow 的实现体）。 |
| `ViewLeft` | `int` | 【作用】RLE 精灵绘制与裁剪视口（putp / vwindow 的实现体）。 |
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
| `exmyll` | `short` | 【作用】设置/返回全局精灵基线 Y（exmyll）。 |
| `exrij` | `short` | 【作用】像素坐标转地图格子坐标（exrij @ 0x10003278）。 |
| `exgm1` | `short` | 【作用】读取地图 (x,y) 处 u16 格子（exgm1 @ 0x100031A5）。 |
| `exgm2` | `short` | 【作用】在 32 字节记录表中查找首条匹配（exgm2 @ 0x10003210）。 |
| `exgop` | `short` | 【作用】取地图格的上下层精灵索引（exgop @ 0x10003154）。 |
| `exbb` | `short` | 【作用】深度测试，达阈值时写 depth 字节 bit（exbb @ 0x10003363）。 |
| `extf` | `short` | 【作用】由两斜率查方向索引（extf @ 0x100037E0）。 |
| `ffxy` | `short` | 【作用】将坐标钳制到 [0,max]（ffxy）。 |
| `rhrff` | `short` | 【作用】从基址读取相关半字/标志（rhrff）。 |
| `vmap` | `int` | 【作用】遍历地图行并将可见格转为绘制（vmap @ 0x1000369F）。 |
| `exmap` | `byte` | 【作用】将 0x4000 字节 mask 转为精灵请求并入树（exmap @ 0x100033F2）。 |
| `ByteCount` | `int` | — |
| `ResetNodes` | `void` | — |
| `CanWrite` | `bool` | — |
| `Length` | `ushort` | — |
| `SetLength` | `void` | — |
| `Data` | `IntPtr` | — |
| `SetData` | `void` | — |
| `Next` | `IntPtr` | — |
| `SetNext` | `void` | — |
| `RequestSprite` | `IntPtr` | 【作用】The sprite pointer of a request record.  A request reuses the node |
| `SortRequests` | `void` | 【作用】sub_1000361D: the request list sorted ascending by its y field.  The |
| `addtre` | `IntPtr` | 【作用】向精灵请求树追加一项（addtre）。 |
| `cleartre` | `void` | 【作用】清空精灵请求树（cleartre）。 |
| `ntre` | `int` | 【作用】排序并绘制请求树中全部精灵（ntre）。 |
| `clripna` | `short` | 【作用】为每屏行生成 span 节点，并按 shift 做水平环绕（clripna @ 0x1000382A）。 |
| `putipna` | `short` | 【作用】将单个精灵按行链绘制（putipna）。 |

#nullable disable
using System;

namespace PalLib;

/// <summary>
/// PALOLD.DLL 导出的 DirectSound 相关入口。
/// 原版 IDirectSound / 每槽位 IDirectSoundBuffer / 主缓冲格式 由 <see cref="Sound"/> 替代：
/// 单路 SDL3 音频流（22050 Hz / 单声道 / 有符号 8 位）+ 512 槽软件混音。
/// 对外可观察契约保持不变：槽位是否已加载、循环标志、Play 时从起点重启、Flush 丢弃非循环缓冲。
/// </summary>
public static unsafe partial class PalApi
{
    /// <summary>
    /// 【作用】初始化 DirectSound 子系统（InitDSound @ 0x100015F8）。
    /// 原版：若 ppDS 已存在则直接返回 0；清零 512 个缓冲指针与循环标志；
    /// DirectSoundCreate → SetCooperativeLevel(hwnd, 3) → 创建 22050 Hz / 8 bit / mono 主缓冲。
    /// 本实现委托 <see cref="Sound.Init"/>，不依赖 hwnd。
    /// </summary>
    /// <param name="hwnd">游戏主窗口句柄（原版传给 SetCooperativeLevel；SDL 后端忽略）。</param>
    /// <returns>
    /// 【返回值】0 表示成功；非 0 表示初始化失败（与原版 HRESULT/错误码约定一致处由 <see cref="Sound.Init"/> 决定）。
    /// </returns>
    public static int InitDSound(IntPtr hwnd) => Sound.Init();

    /// <summary>
    /// 【作用】关闭 DirectSound 子系统（ShutdownDSound @ 0x1000151E）。
    /// 原版：对每个槽位 Stop + Release 并清零指针与循环字节，再释放 DirectSound 对象。
    /// 返回值为循环赋给的最后一个下标（511）；调用方通常忽略。
    /// </summary>
    /// <returns>
    /// 【返回值】若曾存在设备则返回 511（SlotCount-1），否则返回 0。
    /// </returns>
    public static int ShutdownDSound()
    {
        var hadDevice = Sound.Initialized;
        Sound.Shutdown();
        return hadDevice ? Sound.SlotCount - 1 : 0;
    }

    /// <summary>
    /// 【作用】从音效库加载指定槽位的 WAV（LoadDSound @ 0x1000173F）。
    /// 读取 PathName 指向银行中 offset=4*index 处的 WAV，解析 RIFF，创建缓冲并记录循环标志。
    /// </summary>
    /// <param name="index">槽位下标（0..511），对应银行内 4*index 偏移处的资源。</param>
    /// <param name="loop">循环标志字节：非 0 表示循环播放；FlushDSound 只释放 loop==0 的槽位。</param>
    /// <returns>
    /// 【返回值】0 成功；-1 表示 RIFF 头无效（与原版一致）。
    /// </returns>
    public static int LoadDSound(int index, byte loop) => Sound.Load(index, loop);

    /// <summary>
    /// 【作用】播放指定槽位音效（PlayDSound @ 0x10001A0F）。
    /// 若槽位为空则先加载；若已在播放则 Stop + SetCurrentPosition(0) 后从起点重启；写入循环标志。
    /// </summary>
    /// <param name="index">槽位下标（0..511）。</param>
    /// <param name="loop">本次播放的循环标志，写入槽位状态。</param>
    /// <returns>
    /// 【返回值】写入的 loop 字节（与原版返回值一致）。
    /// </returns>
    public static byte PlayDSound(int index, byte loop) => Sound.Play(index, loop);

    /// <summary>
    /// 【作用】释放所有非循环音效缓冲（FlushDSound @ 0x10001AD8）。
    /// 仅释放 loop 字节为 0 的槽位，循环音效保留。
    /// </summary>
    /// <returns>
    /// 【返回值】恒为 0（原版调用方不依赖返回值）。
    /// </returns>
    public static int FlushDSound()
    {
        Sound.Flush();
        return 0;
    }
}

# 音效素材目录

放这里（及其子文件夹）的所有 `.wav` / `.ogg` / `.mp3` 都会被 `Tools/RTT/音频/2. 按文件名自动填充 clip` 扫描。

## 命名规则

文件名里只要**包含**下表任一个关键词（不区分大小写，`_` `-` 空格会被忽略），就会被归到对应槽位：

| 槽位 | 文件名关键词 | 示例文件名 |
|---|---|---|
| 暗杀 | assassinate / assassin / stab / 暗杀 | `assassinate_01.wav` |
| 飞刀命中 | rangedkill / knifehit / knifeimpact / 飞刀命中 | `knife_hit_01.wav` |
| 飞刀出手 | knifethrow / throw / 飞刀出手 / 投掷 | `knife_throw.wav` |
| 石子落地 | stone / pebble / rock / 石子 | `stone_impact_02.wav` |
| 守卫起疑 | suspicious / question / hmm / 起疑 / 怀疑 | `guard_suspicious.wav` |
| 守卫警戒 | alert / alarm / shout / 警戒 / 警报 | `guard_alert.wav` |
| 影子开启 | shadowon / slowmo / slow / 影子开启 / 减速 | `slow_motion_whoosh.wav` |
| 同步执行 | shadowexecute / execute / tick / 同步执行 | `tick_tock.wav` |
| 影子关闭 | shadowoff / toggleoff / 影子关闭 | `ui_toggle_off.wav` |
| 英雄阵亡 | herokilled / herodeath / death / 阵亡 | `hero_death.wav` |
| 英雄受伤 | hurt / damage / 受伤 / ouch | `hero_hurt.wav` |
| 胜利结算 | victory / win / success / 胜利 / 获胜 | `victory_stinger.wav` |
| 失败结算 | defeat / fail / lose / 失败 / 战败 | `defeat_stinger.wav` |

> 一个文件同时命中多个槽位时，按上表**从上到下**取第一个。
> 同一槽位命中多个文件时全部收进 `Clips[]`，播放时随机选一条，所以多变体直接加编号即可（`assassinate_01/02/03`）。

## 导入设置（Unity 里选中音频文件）

- **Force To Mono**：勾上（3D 音效必须单声道，否则空间定位会糊）
- **Load Type**：`Decompress On Load`（短音效别用 Streaming）
- **Compression Format**：短音效用 `PCM` 或 `ADPCM`，长了再 `Vorbis`
- 勾上 **Preload Audio Data**，避免首次播放有一帧延迟

from pathlib import Path
import json,re,hashlib
r=Path(__file__).resolve().parents[1];d=r/'delivery';p=d/'proof';s=json.loads((p/'results.json').read_text(encoding='utf8'))
def f(v):return f'{v:.2f}'
def fmt(q):return f"{f(q['base'])} → {f(q['new'])} ({q['saving_pct']:+.1f}%)"
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
names={'single-hot':'单团起焰 0.085 s','four-side-hot':'四团近侧，0.45 s','unseen-four-side-hot':'四团近侧，0.45 s，陌生相位','late-bright':'四团，0.61 s，陌生相位','packed-smoke':'侧视四团浓烟，2.45 s，烘焙命中','unseen-smoke':'侧视四团浓烟，2.45 s，陌生相位','six-late-bright':'六团，0.66 s，陌生相位','tail-unseen':'单团尾烟，12.6 s，陌生相位'}
md=['# CombatFX 4-4 | 成品包测试','', '**范围：** 对照 4-3c，使用两个实际安装包的独立 DLL 与素材，在 Unity 5.6.6f2 / Gamma / D3D11 / RTX 4060 Laptop 上实绘。没有运行或安装 WOTS，没有测整场游戏 FPS。', '', '## GPU 帧时间（毫秒；越低越好）', '', '960 × 720；两次独立 Unity 进程，每轮每镜头交替 AB/BA 20 对，共 40 对，另有预热。中位数和节省的 GPU 时间百分比（负数表示变慢）；两边同镜头、年龄、原始种子、数量及光照。D3D11 时间戳包住更新、上传、空间场计算和绘制。场景没有完整舰船与游戏海面的渲染成本。', '', '| 场景 | HQ 4-3c → 4-4 | Low 4-3c → 4-4 | HQ P95 前 → 后 | Low P95 前 → 后 |', '|---|---:|---:|---:|---:|']
for k,n in names.items():
 a=s['HQ']['steady'][k];b=s['Low']['steady'][k];md.append(f"| {n} | {fmt(a)} | {fmt(b)} | {f(a['p95_base'])} → {f(a['p95_new'])} | {f(b['p95_base'])} → {f(b['p95_new'])} |")
md+=['','近侧起焰的百分比不能套在整场游戏。晚亮阶段优势有限，单团、Low 或 P95 可能不变甚至变慢。','','### 冷启动、连续移动镜头','', '四个实例，各档各路线每次从空缓存连续绘制 102 帧，保留两个独立进程的结果（逐帧改变年龄和机位），另附实际 GPU 毫秒、墙钟、上传和派发次数的逐帧 CSV。']
for tag in s:
 for scenario,v in s[tag]['moving'].items():md.append(f"- {tag} / {scenario}: {f(v['base'])} → {f(v['new'])} ms；P95 {f(v['p95_base'])} → {f(v['p95_new'])} ms；分时页上传 {v['uploads']} 次，实时空间场计算 {v['live']} 次。")
v=s['Low']['moving']['packed-cold-start']; rr='；'.join(f'{f(a)} → {f(b)} ms' for a,b in v['round_p95']);md.append('**Low 冷分页 P95 单列：** '+rr+'。首次出现卡顿有显著波动，不能承诺 Low 的卡顿尖峰改善；也不能只凭这些帧归因于纹理上传。')
md+=['','## 画面、回归、资源','', '真实 ZIP 的既有通路验收覆盖帧率保护边界、海面接口 v2/每场重置、备用美术、原版飞机/鱼雷水花、不按数量裁掉，以及组件关闭。历史 PassParity 的日志文案仍写着 4-3b，但本次控制 DLL 来自锁哈希的 4-3c。单独的早期美术对照仍使用 4-3b 源。']
for tile,tag in [(512,'HQ'),(256,'Low')]:
 log=(p/f'unity-d3d11-{tile}.log').read_text(encoding='utf8',errors='replace');m=re.search(r'\[NavalFX\] PASS (\d+) checks',log);md.append(f"- {tag} 最终独立运行：{m.group(1)+' 项通过' if m else '未全过；见原日志'}。")
if (p/'Low-initial-one-LSB.log').exists():md.append('- 最终 Low 首轮历史 Cache1/混合逐位对照在 135 对图中有 1 个像素、一个颜色通道差 1/255，触发零容差失败。首轮日志已保留，复验不改阈值或美术。不要把复验通过说成所有设备、镜头都逐位无损。')
for tag in s:
 v=s[tag]['visual'];md.append(f"- {tag} 新旧实际绘制 {v['frames']} 对、{v['pairedPixels']:,} 个同位置像素；RGBA 逐位相同 {v['rgbaExact']} 对。最大单帧 RGB 平均误差 {v['worstMeanRGB']:.6f}/255，最大单通道差 {int(v['peakRGB'])}/255，轮廓蒙版最差 IoU {v['worstIoU']:.6f}。覆盖固定视角、逐帧转镜头、三档尺寸、多组相位、强风和冷首帧。")
md+=['- 未知相位与缺页的第一张成熟烟和 4-3c 的 RGBA 一致；故意损坏已登记的页时仍与 4-3c 逐像素一致，不是显示游戏原生粒子或补播。嵌套/辅助镜头、遗漏 Post 的验收检查原粒子状态、深度和命令缓冲恢复。','- 热段算法没有种子查表门槛，4,096 个相位都可触发；实际渲染抽验多组（含末端），不是逐一看过 4,096 种。实时空间场每实例独立，按当前风、原始相位和年龄，在同一相机命令缓冲中先计算、后画一次。','']
for tag in s:
 v=s[tag]['stress'];q=s[tag]['residency'];md.append(f"- {tag} 压满：56 个分时页（{int(v['forcedLruPeak'])/1048576:.0f} MiB），{v['evictions']} 次换页，8 个实时场（{int(q['livePeakBytes'])/1048576:.0f} MiB）。12 个实例同时出现时未拿到场的画原 4-3c；保护触发后两池记账归零，可以恢复。{v['pageUploads']} 次主线程上传累计 {v['pageUploadMainThreadTotalMs']} ms，不是每帧耗时。")
md+=['','48 MiB 是附加 3D 纹理有效图素合计，不是整游戏显存上限。42 MiB 的可复用页还保留 Unity 可读 CPU 副本，另有索引、一个 0.75 MiB 上传缓冲和有界后台解码缓冲。memory.csv 为 Unity 进程的 DXGI local/nonlocal 与进程内存快照；驱动可能延迟回收，不把差额说成插件精确占用。安装包增加约 114 MiB/档磁盘，不是一次性读入内存。','','## 如何核对','', '- 上一级的相对路径清单 delta-from-4_3c-HQ/Low.json 含基线及候选 SHA，新增文件标 ABSENT。全部原始美术/兜底 shader、Cache1 和其他特效哈希没变。','- 两个 ZIP 的程序集在同进程交替运行；仅测试副本的原 DLL 改程序集名以容许并存，不改 IL。Unity 5.6 不能同时打开两份相同 AssetBundle，A/B 共享逐字节相同的 4-3c 原始 shader 和贴图；优化 shader、页和实时场从实际 4-4 ZIP 加载。另有完整的每档 ZIP 正常启动、关闭验收，不共享。','- compare-HQ/Low.jpg：同位画面左为 4-3c，右为 4-4。frames/ 是原生抽样 PNG；visual.csv 含每一帧颜色、alpha、轮廓和实际分支；bench*.csv 保留所有样本；stress/residency 为异常及回收记录。','- hosts.txt 是 TwoOceans 主机引用与原插件回调的离线兼容检查。不等于所有版本、所有模组都实测。','','## 安装包 SHA-256','']
for tag in s:
 z=d/f'WotsCombatFX-cache4_4-0.4.1-{tag}.zip';md.append(f"- {tag} ({z.stat().st_size:,} B): {sha(z)}")
md.append(f"- 公用 DLL: {sha(r/'dist/NavalFX/NavalFX.dll')}")
(p/'RESULTS.md').write_text('\n'.join(md)+'\n',encoding='utf8')

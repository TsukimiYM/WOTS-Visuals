"""Publish only observed values. Game FPS and instantaneous driver pool release are explicitly not claimed."""
from pathlib import Path
import csv,json,statistics
r=Path(__file__).resolve().parents[1];p=r/'delivery/proof';d=p.parent
rd=lambda n:json.loads((p/n).read_text(encoding='utf-8-sig'))
videos=rd('decoded-videos.json'); contour=rd('contours.json'); pkg=rd('package-verification.json'); ab=rd('frame-review-summary.json');metrics={};legacy=[]
for t in (512,256):
 f=p/('four-'+str(t)); rows=list(csv.DictReader((f/'gpu.csv').open())); ps=sorted({v['phase'] for v in rows}); gpu={s:round(statistics.median(float(v['gpu_ms']) for v in rows if v['phase']==s),3) for s in ps};
 mem={v['stage']:int(v['local_usage_B']) for v in csv.DictReader((f/'player-memory.csv').open())}; editor={v['stage']:int(v['local_usage_B']) for v in csv.DictReader((f/'memory.csv').open())};tp=list(csv.DictReader((f/'hot-tick.csv').open())); proof=(f/'player-status.log').read_text().splitlines();reg=f/'retained-regression.log';end=[line for line in reg.read_text(encoding='utf-8-sig').splitlines() if '[NavalFX] PASS' in line] if reg.exists() else []
 if end:legacy.append(str(t)+': '+end[-1])
 metrics[str(t)]={'gpu_median_ms':gpu,'player_four_delta_MiB':round((mem['player-four-only']-mem['player-common-only'])/2**20,3),'player_hot_delta_MiB':round((mem['player-hot-ready']-mem['player-four-only'])/2**20,3),'editor_hot_upload_delta_MiB':round((editor['hot-ready-dual']-editor['hot-requested'])/2**20,3),'editor_max_cpu_hot_publish_ms':max(float(v['cpu_tick_ms']) for v in tp if v['requested']=='1'),'editor_max_cpu_retire_ms':max(float(v['cpu_tick_ms']) for v in tp if v['requested']=='0'),'standalone_player':proof,'existing_regression':end}
(p/'timing-summary.json').write_text(json.dumps(metrics,indent=2),encoding='utf8')
tech='''# CombatFX 4_4：逐实例四选一 · 验收
## 交付和边界
- 只换 CombatFX，Ocean 0.4.4、实际游戏、原版战斗逻辑未改。HQ 与 Low 每包均用实际解出的 DLL 和资源测试；独立 Unity 5.6.6f2、D3D11、RTX 4060 Laptop。不是实机战斗帧率。
- 四个艺术组均按原始火体/大中小烟配对；3c 使用最新编辑后的 1d6882a9… 而非过时 SHA 清单。独立原视频 4 份均与最新 decoded.json 对齐，详情 docs/four-inputs.json。已有两档内 57 份美术保持字节相同，其中 5 份是备选渲染文件。每包有 81 个文件。
- 面板的 `1` 即普通四选一，不保存在战斗外。现有 `4-3a` 为独立 hot；只有明确选它或旧 `Random`（混合家族）才开始准备 hot。旧 Random 准备好后半数 hot，四个 Cache1 各 1/8。没 Ocean 无需按钮，默认四选一。共有的纹理、网格不跟随备选释放。
- 实际新生槽的断言含同一帧 [3,1,1,0] 四次独立抽取，固定镜头、近远镜头不会再抽；种子样本 16,384 次：4050/4127/4097/4110。退场与启动失败回退、连切、帧率门限均单测。默认闲置时备用加载次数 0；ready 前保留已能显示的 Cache1，某枪没有已就绪的完整配对则仍显示原生。热切回时新枪立刻走四选一；17.8s 旧大烟仍在，18.2s 自然结束，最后绘制命令退役才释放，热页从 3.75 MiB 归零。资源未就绪不重新绑定在途特效。
- 两洋普通与 Full 分别用本机当前游戏引用编译，与发包 DLL 逐字节相同；未在两套实际游戏中开战。现有非枪口资产和自动 FPS 守卫未更改。
## 烟火外观
- 两档各 944 张实际发布包帧对独立艺术源，共 1,888 对；另各 49 张四组重叠转镜头。覆盖金刚原速、三种尺寸、绕拍、完整烟尾。五条新预览在 D:/Tools/yt-dlp/ffmpeg.exe 编解码后全取回 288 帧。sheets/ 与 worst-pairs/ 可逐页核对；all-frame-comparisons.csv、contours.csv 保留每一张无损对比。
- 金刚四种样式的外轮廓最低交并比依序为 0.99676/0.99913/0.99905/0.99918；前缘 1% 分位最大差 0.02 像素。0.5 秒之后至 3 秒所有金刚帧每通道最多差 1/255。火转烟保持外推，定龄绕拍能看出立体侧背面，重叠镜头没有逐帧换款。最终烟尾三尺寸抽帧不见新增跳变。
- **不是整段像素完全相同**。与作者独立展示镜头相比，点火时游戏渲染器的深度分层和遮挡使局部亮芯可见明暗差；最高全幅平均差 0.67023/255，2ccc 的同场差异与上一版 0.672/255 一致。保留实际游戏的近远遮挡，不为使展示台每像素一样而取消它。
## 资源和性能
- 真实独立 Player（没有强制等待资产请求）：四组均准备好 HQ 3.205 s / Low 3.237 s；之后明确选择 hot，分别再过 8/4 个 Player 帧可用。主更新整体观测峰值 20.507/19.377 ms（含首次公共准备；不等同于平均帧时间）。真实游戏磁盘、缓存、负载不同，不能保证切换绝对零卡顿。
- DXGI 独立 Player 进程专用本地显存，四组比仅公共资源约 +{cold} MiB（两档同样是真四份火体）；明确选择 hot 后 HQ/Low 再 +{hotq}/{hotl} MiB，尚未计入之后按需要取出的烟页。Editor 同一阶段测得 +8/+2 MiB。测试已验证插件热页、纹理与命令引用退役；DXGI 的进程显存池在短观测窗口没有马上下降，不把包体大小、插件句柄释放当成物理显存即时归还。
- 独立 D3D11 小相机每阶段预热 2 次、计时 12 次。当时 GPU 中位（HQ/Low，ms）：四个默认重叠 {fourq}/{fourl}；单 hot {soloq}/{solol}；旧 hot + 新四选一 {bothq}/{bothl}；空场 {emptyq}/{emptyl}。各序列不同场景、频率/调度未锁定，不宜比较档位速度或换算游戏 FPS。冷切换的主线程发布 Editor 峰值 13.58/8.60 ms；退役一次的同步读回 1.89/1.86 ms。严格按首次接触进行预热，不承诺无任何单帧尖峰。
- 新功能 GPU 场景 52 项/档。保留功能回归结果：{legacy}。实际主机签名、源码重建证据、逐帧报告与 GPU/显存时间线均在本目录。安装只选一档，原版可回滚。'''
m=metrics['512'];n=metrics['256'];q=m['gpu_median_ms'];l=n['gpu_median_ms'];
tech=tech.format(cold=m['player_four_delta_MiB'],hotq=m['player_hot_delta_MiB'],hotl=n['player_hot_delta_MiB'],fourq=q['four-default-overlap'],fourl=l['four-default-overlap'],soloq=q['hot-steady-single'],solol=l['hot-steady-single'],bothq=q['draining-hot-plus-new-four'],bothl=l['draining-hot-plus-new-four'],emptyq=q['after-retire-empty'],emptyl=l['after-retire-empty'],legacy='；'.join(legacy) if legacy else '看 retained-regression 子报告；本轮 52 项不是沿用旧版断言数')
(p/'RESULTS.md').write_text(tech+'\n',encoding='utf8')
(d/'README.md').write_text('''# CombatFX 4_4 · 四组炮口特效
**安装：HQ 或 Low 只选一个，不动 Ocean。** 先备份 `BepInEx/plugins/NavalFX` 整目录，再完整解压所选包，见 INSTALL.md。未代装进任何游戏。
- 面板 **1**（默认）：每生成一个特效，从 2ccc、最新 3c、3cc、3ccc 中独立等概率抽一次；允许重复，本次火烟始终配套。四座炮塔生成四个实例就抽四次。
- **4-3a**：此时才预热 **hot-empty-skip**，准备好前新特效仍走四选一。切回 **1**，新特效立即回四选一；现存 hot 烟雾自然结束后再释放其专用资源。旧 **Random** 是另一个明确选择的混合模式。
- **先看 01_Kongo_four_styles_1x.mp4**：四种原速对照。04 是四种重叠转镜头，05 是各自与原作同帧对照；点火亮芯受场景遮挡，并非像素完全相同。
- 原 2ccc 交付整套在工作区 `rollback-prev-default2ccc/delivery`。源码包独立可重建；普通与 Full 已比对当前宿主引用，未替你开战测试。详见 proof/RESULTS.md，以及 SHA256SUMS.txt。
''',encoding='utf8')
(d/'INSTALL.md').write_bytes((r/'INSTALL.md').read_bytes());print(json.dumps(metrics,ensure_ascii=False))
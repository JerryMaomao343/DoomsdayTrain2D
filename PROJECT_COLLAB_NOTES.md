# DoomsdayTrain 协作经验与项目约定

最后整理时间：2026-04-16

本文件用于沉淀当前项目和后续协作时已经反复确认过的实现偏好、技术约定、常见坑点与回归注意事项，减少重复试错。

## 信息来源

- `D:\Project\doomsdaytrain\chat_exports\codex\005_rollout-2026-04-14T10-08-29-019d89bf-4d94-79c0-b0da-ebbbeefd0488_给角色加一个顶点外扩描边，再修改之前的点击功能，点击角色会出现描边，然后弹出UI.md`
- `D:\Project\doomsdaytrain\chat_exports\codex\006_rollout-2026-04-14T11-52-44-019d8a1e-c150-70d1-8449-0b5cfb5ab5a0_目前项目里有哪些是能做优化在webgl性能表现的.md`
- 当前仓库中的已落地脚本、场景和预制体状态

## 项目范围

- 当前主要开发目标是 `D:\Project\doomsdaytrain\DoomsdayTrainURP`
- 仓库里有多个 Unity 工程时，默认优先检查并修改 `DoomsdayTrainURP`
- 很多需求都直接依赖场景里手摆的锚点、相机和 UI 预制体，因此“以场景作者摆好的结果为准”是核心原则

## 协作层面的明确偏好

- 用户偏好直接落地，不喜欢长时间停留在抽象方案讨论
- 用户更相信“显式引用”和“场景里看得见的锚点”，不喜欢运行时动态猜测
- 不希望为了实现功能而强行重塑已有 UI 布局、角色结构或相机摆位
- 新功能如果可以独立挂在 `EventManager`、相机或独立控制器上，就不要继续把逻辑堆进 `TrainController`
- 修改时要尽量避开与当前任务无关的脏改动，尤其是音频、材质和资源侧的手调内容

## 已形成的实现约定

### 1. 角色点击与角色卡

- 角色点击链路以 `TrainCameraInput -> UIManager.ShowCharacterPanel(CharacterSelection)` 为主入口
- 角色能被点击的前提是有 `Collider`，`NavMeshAgent` 本身不会被 `Physics.Raycast` 命中
- 角色描边使用顶点外扩描边思路，描边宽度范围曾明确压到 `0..0.001`
- `UICharacterInfo.prefab` 由 `UIManager` 负责实例化和显示
- `UICharacterInfo` 不能在运行时被强行改尺寸、锚点、缩放，否则现成布局会被挤坏
- 角色卡弹出应保持“右侧滑入 + 淡入”，而不是通用按钮面板那套缩放动画
- 角色卡根节点不应阻断 backdrop 的关闭点击，根图像 `Raycast Target` 应按需关闭

### 2. 角色卡构图规则

- 角色特写构图不再依赖角色身上手填 offset
- 构图定位应直接读取 `UICharacterInfo` 下的 `PlayerPoint`
- 后续如果要调人物在画面中的落点，优先改 `UICharacterInfo.prefab` 里的 `PlayerPoint`
- 面板位置和相机构图需要联动，不能再写死为单一 viewport 常量

### 3. 角色数据绑定

- 角色信息面板 v1 采用 `ScriptableObject` 配数
- 数据源是 `CharacterProfileData`
- 角色对象通过 `CharacterSelection` 持有各自的 `CharacterProfileData`
- 面板绑定由 `UICharacterInfoView` 负责，不要把大量节点查找散落到 `UIManager`
- 角色未配置数据时，面板也应安全打开并显示默认值，避免空引用

### 4. 相机总览规则

- `OverViewCamera` 的旋转是“作者真值”，默认总览视角必须尊重它
- 默认总览不应再通过老的 `LookAt` 逻辑反推旋转
- 总览的“默认旋转”和“绕哪个点旋转”必须拆开
- 旋转中心单独由 `overviewPivotAnchor` 控制
- 调 pivot 不应该强行改变默认看向
- 总览拖拽时：
- 水平旋转优先绕世界 `Y`
- 垂直俯仰再绕当前相机 `right`
- 不能把拖拽偏移直接叠到一个本身已有俯仰角的本地旋转上，否则会出现怪异倾斜

### 5. 角色特写相机规则

- 角色特写优先使用场景里的 `CharacterCamera` 作为作者摆好的参考姿态
- 角色特写不应通过“谁离 CharacterCamera 最近”之类的方式动态猜参考角色
- 如果引用必须推导，也要在启动时缓存一次，而不是随角色实时站位反复重算
- 当 Kira 走到 Hans 身边时，历史上出现过“再次点击只轻微推进”的问题，根因就是运行时参考关系被污染
- 这一类问题的修复方向始终应该是“改成显式引用或一次性缓存”，而不是继续增加动态推导逻辑

### 6. 对话系统规则

- 对话系统应尽量挂在 `EventManager` 或独立导演脚本上，不要把整套交互塞进 `Train`
- 对话开始前的走位应优先复用场景里的 `TalkPoint`
- 角色应先正常走到点，再开始后续对话动作，避免“吸过去”
- 用户不喜欢为了修 Animator 初次慢动作而引入复杂预热逻辑
- 如果对话动作表现异常，优先检查：
- Animator Controller 里的 transition
- speed multiplier
- motion time
- root motion
- 而不是先叠更多运行时状态机包装
- `F1-F4` 的角色控制功能不能因为加入 `F5` 交谈被长期占用或失效

### 7. 对话气泡规则

- 说话气泡最终优先用场景里显式放好的点位，而不是复杂的头骨自动解析
- 当视角不在车内时，不应该显示对话气泡
- 气泡系统应该尽量通用，但可见性必须服从当前镜头状态

### 8. UI 音效规则

- 全局 UI 音效已明确分流
- 面板开关、角色卡开关、backdrop 关闭使用 `UIPop1_N`
- 普通按钮点击使用 `UIPop2_N`
- 动态实例化的按钮也要自动接入音效路由
- 不要让运行时脚本不断覆写用户在 Inspector 里手调好的音效参数

### 9. 音频系统规则

- 车内外听感是项目的重要体验层，已有 `TrainObservationAudioSystem`
- 桌面端可以保留更完整的滤波表现，但 WebGL/小游戏端不能依赖 `AudioLowPassFilter` 一类高级滤波
- Web 端要优先保证“音量压低/恢复”可用，再考虑额外的闷感模拟
- 不能让多个脚本互相抢写同一个 `AudioSource.volume`
- 更稳定的结构是：
- 业务脚本负责自己的基础音量
- 观察系统只在最终输出层乘一个观察倍率
- 如果需要让用户在 Inspector 里方便调音，优先给预制体放可见的模板 `AudioSource`
- 如果运行时必须临时创建音频对象，也应基于模板参数，而不是每次从零硬编码
- 不要每次进入游戏都强制刷新现成 `AudioSource` 的 3D 范围和其它手调参数
- `TrainInteriorAudioEmitter` 之类的组件应尊重当前 `AudioSource.clip`，脚本里的 `clip` 只做兜底

### 10. Trail / 材质 / 特效规则

- 不要运行时覆写已有 Trail 组件的材质和颜色，这会让后续手工调特效变得很痛苦
- 历史上出现过“所有 Trail 都变紫”的问题，本质上就是运行时统一覆写了材质
- 新增镜头特效、天气特效时，优先做成独立组件挂在相机侧，不要塞进 `TrainController`
- 调试型、氛围型功能尽量做成方便拆卸的独立模块

## UI 预制体实践补充

- UI 表现优先以预制体里已经摆好的节点为准，不要为了“自动补齐”在运行时创建替代结构
- 地图面板这类带开场演出的 UI，圆形展开节点应直接使用预制体中的显式对象，例如 `BackgroundCircle` 或 `BackGroundCircle`
- 脚本职责应是“查找并驱动现有节点”，而不是运行时生成圆形遮罩、替换 Sprite 或重建按钮外观
- 不要依赖 `UI/Skin/Knob.psd`、`UI/Skin/UISprite.psd` 这类 Unity 内置皮肤资源；不同版本、平台或打包环境下可能不存在
- 如果 UI 关键节点缺失，优先给清晰 Warning 并保留基础可用性，不要自动创建一个和预制体风格不一致的临时替代品

## WebGL / 小程序方向的明确经验

- 这项目的 WebGL 方向应默认按 `URP` 工程考虑
- WebGL 默认跑 `High Fidelity` 成本太高，应优先单独准备一档偏 `Performant` 的质量档
- 第一优先级性能问题不是零碎脚本，而是：
- 高规格质量档
- SSAO 和全屏屏幕空间效果
- 高频 `Instantiate/Destroy`
- 音频系统的全局扫描
- WebGL 已明确的优化优先顺序：
- 先做 WebGL 专用质量档
- 再做对象池
- 再砍高成本全屏效果
- 最后压贴图和字体资源
- 历史审查中明确提到的热点包括：
- `OutlineRendererFeature`
- `EnemySpawner`
- `MachineGunTurret`
- `CannonTurret`
- `Projectile`
- `TrainCarObserver`
- `TrainObservationAudioSystem`
- `TMP Settings` 的 fallback 字体
- 高频战斗对象、子弹、爆炸、Trail、临时音频 emitter 都适合对象池化
- 运行时 `new Material(...)` 这类做法在 WebGL 上要特别谨慎

## Unity / MCP 协作经验

- Unity 里很多问题不是代码没写，而是场景序列化引用没接上
- 排查 UI 没显示、音频没生效、特效没触发时，要优先检查：
- 运行时实例是否真的被创建
- 场景对象字段是否为 `null`
- 预制体或场景实例上的组件是否真的挂上
- Unity MCP 自己的 WebSocket warning 经常是工具侧提示，不等于项目脚本错误
- 验证时最好同时看：
- 编译是否通过
- 场景 / prefab 文本是否已保存
- 运行态读取到的序列化值是否正确

## 当前最值得继续留意的脆弱点

- 角色特写相机历史上较脆弱，尤其是角色靠近后参考姿态被污染的问题
- 总览相机的默认旋转、拖拽旋转与 pivot 关系比较敏感，未来改动时容易回归
- WebGL 音频体验不能简单照搬桌面端，需要持续按平台能力做兜底
- 任何会在运行时强改现有 prefab 布局、材质或音频参数的脚本，都很容易再次引发“编辑器里调好了，进游戏又变了”的问题

## 后续开发建议

- 新功能优先先问自己两个问题：
- 这个逻辑能不能挂在更独立的控制器上，而不是继续堆进 Train
- 这个参数能不能直接读取场景里已有的锚点或参考物，而不是运行时猜
- 遇到“第一次不对，第二次正常”的问题时：
- 先查 Animator Controller、序列化值、运行时状态初始化
- 不要第一反应就叠复杂预热和补偿逻辑
- 任何需要用户继续手调的效果，优先保留可见组件和模板，不要藏在运行时临时对象里

## 给未来会话的简短结论

- 默认工程是 `DoomsdayTrainURP`
- 默认尊重场景作者摆好的相机、锚点和 UI
- 相机和 UI 构图优先读显式点位：`OverViewCamera`、`overviewPivotAnchor`、`CharacterCamera`、`PlayerPoint`、`TalkPoint`
- 角色卡不要运行时缩放或重排现成布局
- UI 音效固定：`UIPop1_N` 是面板开关，`UIPop2_N` 是普通按钮
- WebGL 优先级：质量档、对象池、全屏效果、资源压缩
- 如果某逻辑看起来越来越依赖“动态猜”，通常方向已经偏了，应改回显式引用

## 2026-04-17 地图 UI 追加经验
- 地图面板的 `BackgroundCircle`、`ExitBtn` 这类关键演出节点必须直接使用 prefab 中已摆好的对象，脚本不要再运行时兜底创建替代按钮或遮罩
- 地图面板按钮要统一接入 `UIAudioRouter`：地点按钮走 `UIPop2_N`，关闭按钮走面板开关音效
- 地图面板按钮点击动画应基于 prefab 里按钮自身的原始缩放做轻微压下再回弹，不要把所有按钮强行重置成 `Vector3.one`

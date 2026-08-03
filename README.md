# 🎬 抖音直播伴侣弹窗监控提醒工具

基于 WPF .NET 8 的 Windows 桌面端直播弹窗监控提醒工具。

**自动检测直播伴侣断播/违规弹窗 → 声音告警 + 手机推送 + 截图存档。**

---

## ✨ 功能特性

| 功能 | 说明 |
|------|------|
| 🔍 **窗口自动发现** | 自动扫描所有「直播伴侣」相关窗口，无需手动选择 |
| 🖼️ **模板匹配** | OpenCV 图像匹配，将弹窗截图放入 `templates/` 文件夹即可识别 |
| ✅ **多帧确认** | 连续多帧命中才触发告警，杜绝误报 |
| 🔇 **去重冷却** | 同一弹窗 10 秒内不重复告警 |
| 🔊 **声音提醒** | 触发告警时连续蜂鸣，点击停止监控时停止 |
| 📱 **微信推送** | 支持 Server酱，告警实时推送到微信 |
| 📱 **iOS 推送** | 支持 Bark，推送到 iPhone |
| ☎️ **电话通知** | 支持阿里云语音 VMS，告警时直接拨打手机并 TTS 播报告警类型 |
| 📸 **截图存档** | 告警时自动保存截图到 `screenshots/` 文件夹 |
| 📋 **日志记录** | Serilog 结构化日志，自动轮转 |
| 🛡️ **WatchDog** | 守护进程，监控 CPU/内存/GDI 资源，异常自动恢复 |
| 🔄 **配置热更新** | 修改 `config.json` 无需重启 |
| 📌 **系统托盘** | 关闭窗口最小化到托盘，后台静默运行 |

---

## 🖥️ 系统要求

- **操作系统**: Windows 10 (1903+) 或 Windows 11
- **运行环境**: [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)（若使用独立 exe 版本则无需安装）
- **依赖软件**: [抖音直播伴侣](https://streaming.douyin.com/) (PC 版)

---

## 📦 下载与安装

### 方式一：下载编译好的 exe（推荐）

1. 从 Release 页面下载 `DouyinMonitor.zip`
2. 解压到任意文件夹
3. 双击 `DouyinMonitor.UI.exe` 运行

### 方式二：自行编译

```bash
# 1. 克隆项目
git clone https://github.com/yourname/DouyinLiveMonitor.git
cd DouyinLiveMonitor

# 2. 还原依赖
dotnet restore

# 3. 编译
dotnet build -c Release
```

---

## 🚀 使用方法

### 第一步：准备模板图片

将直播伴侣的弹窗截图（PNG 或 JPG）放入 `templates/` 文件夹：

```
templates/
├── 直播已断开.png      # 断播弹窗
├── 内容审核提醒.png    # 内容违规弹窗
├── 账号异常.png        # 账号异常弹窗
└── ...                 # 其他弹窗模板
```

> **截图技巧**：在直播伴侣弹窗出现时，使用微信截图或 Snipaste 截取弹窗区域，只保留弹窗核心内容。文件名将作为告警类型名称。

### 第二步：配置推送（可选）

编辑 `config.json` 中的 `push.channels` 部分：

**微信推送（Server酱）**：
1. 访问 [https://sct.ftqq.com/](https://sct.ftqq.com/)，微信扫码登录
2. 获取 SendKey
3. 在 `config.json` 中配置：
```json
{
  "name": "Server酱 (微信推送)",
  "type": "serverchan",
  "sendKey": "SCT你的SendKey",
  "enabled": true,
  "priority": 1
}
```

**iPhone 推送（Bark）**：
1. 在 App Store 搜索并安装 Bark
2. 打开 Bark，复制设备 Key
3. 在 `config.json` 中配置：
```json
{
  "name": "Bark (iPhone推送)",
  "type": "bark",
  "sendKey": "你的Bark设备Key",
  "enabled": true,
  "priority": 2
}
```

**电话通知（阿里云语音 VMS + TTS 播报）**：

适合无人直播场景下"非接到电话不算告警送达"的需求。告警触发时，阿里云会立即拨打你配置的手机号，接通后用 TTS 引擎读出弹窗类型。

一次性准备工作（在 [阿里云控制台](https://dyvms.console.aliyun.com/) 完成，约 1-2 个工作日）：
1. 完成阿里云账号实名认证
2. 开通"语音通信"服务
3. 申请号码池，获得一个**主叫号码** `CalledShowNumber`（如 `057188xxxxxx`）
4. 申请 TTS 模板（带变量 `${alertType}`），审核通过后获得 `TtsCode`（如 `TTS_2xxxxxxx`）
5. RAM 控制台创建子账号，授权 `AliyunDyvmsFullAccess`，记下 AccessKeyId / Secret
6. 在 `config.json` 中配置：
```json
{
  "name": "阿里云电话通知 (TTS)",
  "type": "aliyun_vms",
  "accessKeyId": "LTAI你的AccessKeyId",
  "accessKeySecret": "你的AccessKeySecret",
  "calledShowNumber": "057188xxxxxx",
  "calledNumber": "13800138000",
  "ttsCode": "TTS_2xxxxxxx",
  "ttsParam": "{\"alertType\":\"${alertType}\"}",
  "enabled": true,
  "priority": 0
}
```

`ttsParam` 支持的占位符：`${alertType}` / `${alertTitle}` / `${alertDetail}` / `${windowTitle}` / `${time}`。模板里有几个变量，这里就填几个键。

> **安全提醒**：AccessKey 是高权限凭据，**只用 RAM 子账号 AK，绝不用主账号 AK**。`config.json` 已被 `.gitignore` 排除，不会被意外提交。

### 第三步：启动监控

1. **打开抖音直播伴侣**（先启动直播伴侣，再启动本工具）
2. **双击 `DouyinMonitor.UI.exe`** 启动监控工具
3. **点击「▶ 开始监控」**按钮
   - 工具会自动扫描所有直播伴侣窗口
   - 状态栏显示 `✅ 正在监控 X 个窗口` 即表示成功
4. 当弹窗出现时，工具自动：
   - 🔊 发出蜂鸣告警声
   - 📱 推送消息到手机（如已配置）
   - 📸 保存截图到 `screenshots/` 文件夹
   - 📋 在「告警历史」页面查看记录

### 第四步：停止监控

- 点击 `⏹ 停止监控` 按钮（蜂鸣声立即停止）
- 或关闭窗口（自动最小化到系统托盘继续运行）
- 右键系统托盘图标可彻底退出

---

## ⚙️ 配置说明

完整配置项见 `config.json`：

| 配置节点 | 说明 | 默认值 |
|----------|------|--------|
| `capture.frequency.normalMs` | 正常状态截图间隔（毫秒） | 1000 |
| `capture.resolution` | 截图分辨率 | 1920×1080 |
| `recognition.templateMatchThreshold` | 模板匹配阈值 (0~1) | 0.85 |
| `recognition.multiFrameConfirmCount` | 多帧确认次数 | 3 |
| `alert.coolDownSeconds` | 同类型告警冷却秒数 | 10 |
| `alert.queueCapacity` | 推送队列大小 | 100 |
| `watchdog.heartbeatTimeoutSeconds` | 心跳超时 | 15 |
| `watchdog.cpuWarningThreshold` | CPU 告警阈值 (%) | 80 |
| `logging.minimumLevel` | 日志级别 | Information |

> 修改配置后保存，无需重启自动生效。

---

## 📁 项目结构

```
DouyinLiveMonitor/
├── src/
│   ├── DouyinMonitor.UI/              # WPF 用户界面
│   ├── DouyinMonitor.Core/            # 业务协调层
│   ├── DouyinMonitor.CaptureEngine/   # 截图引擎 (PrintWindow + BitBlt)
│   ├── DouyinMonitor.RecognitionEngine/ # 识别引擎 (OpenCV 模板匹配 + 多帧确认)
│   ├── DouyinMonitor.AlertEngine/     # 告警状态机
│   ├── DouyinMonitor.PushService/     # 推送服务 (Server酱/Bark/企微/自定义Webhook)
│   ├── DouyinMonitor.ConfigService/   # 配置管理 (JSON 热更新)
│   ├── DouyinMonitor.LogService/      # 日志服务 (Serilog)
│   ├── DouyinMonitor.WatchDog/        # 守护模块 (健康检查)
│   └── DouyinMonitor.Shared/          # 共享类型定义
├── tests/
│   └── DouyinMonitor.UnitTests/       # 单元测试 (24 个测试用例)
├── templates/                         # 📌 弹窗模板图片（放这里）
├── screenshots/                       # 📸 告警截图自动保存
├── logs/                              # 📋 运行日志
└── config.json                        # 配置文件
```

---

## 🔧 常见问题

### Q: 点击开始监控后卡在「正在扫描窗口」？
A: 确保先打开了抖音直播伴侣。如果已打开但扫不到窗口，尝试以管理员身份运行。

### Q: 弹窗出现了但没有告警？
A: 检查以下几点：
1. `templates/` 文件夹是否有模板图片（PNG/JPG）
2. 模板图片和弹窗是否匹配 — 查看 `screenshots/` 下保存的截图对比
3. 降低 `templateMatchThreshold`（如 0.75）提高容错率
4. 查看 `logs/` 下的日志排查

### Q: 手机收不到微信推送？
A: 检查 `config.json` 中 `sendKey` 是否正确，`enabled` 是否为 `true`。如果仍不行，检查应用目录下的 `push_debug.log` 查看请求失败原因。

### Q: CPU 占用太高？
A: 增大 `capture.frequency.normalMs`（如改为 2000ms），已默认 1000ms。

### Q: 如何开机自启？
A: 将 `config.json` 中 `application.startOnBoot` 设为 `true`（功能开发中），或手动创建快捷方式放入 Windows 启动文件夹。

---

## 🛠️ 技术栈

| 技术 | 用途 |
|------|------|
| .NET 8 + WPF | 桌面界面 |
| OpenCvSharp4 | 图像模板匹配 |
| Serilog | 结构化日志 |
| CommunityToolkit.Mvvm | MVVM 架构 |
| Server酱 / Bark API | 手机推送 |

---

## 📝 License

MIT License

---

## 🤝 贡献

欢迎提交 Issue 和 Pull Request。

---

## 📦 打包分享给他人

### 生成独立 exe 程序

```bash
cd H:\DoJ\DouyinLiveMonitor
dotnet publish src/DouyinMonitor.UI/DouyinMonitor.UI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```

编译完成后，`publish/` 文件夹中会生成 `DouyinMonitor.UI.exe` 单文件程序。

将以下文件打包成 zip 发给他人即可：
```
publish/
├── DouyinMonitor.UI.exe    # 主程序
├── templates/              # 模板文件夹（含示例模板）
├── config.json             # 配置文件
└── README.md               # 使用说明
```

> **注意**：对方无需安装 .NET Runtime，直接双击 exe 即可运行。

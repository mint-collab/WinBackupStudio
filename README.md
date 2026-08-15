# WinBackup Studio

一个符合 Windows 11 设计规范的精致备份工具，使用 C# / ..NET 8 / WPF 构建。支持多种备份模式、加密压缩、定时调度、完整性验证与一键恢复。

---

## 功能特性

### 备份模式

| 模式 | 说明 |
|------|------|
| 完整备份 | 备份所有选定文件，生成独立归档 |
| 增量备份 | 仅备份自上次任意备份以来变动的文件 |
| 差异备份 | 仅备份自上次完整备份以来变动的文件 |
| 选择性备份 | 运行时勾选需要备份的文件 |

### 安全与压缩

- **AES-256-CBC 加密**：使用 PBKDF2-SHA256（100,000 次迭代）派生密钥
- **ZIP 压缩**：支持无压缩 / 最快 / 最优三级压缩
- **口令安全**：口令仅驻留内存，`[JsonIgnore]` 标注，持久化前显式置空，日志不记录

### 完整性验证

- 每个归档附带 `.manifest.json` 清单（路径 / 大小 / 修改时间 / SHA-256）
- 支持快速清单校验与深度哈希校验
- 列出缺失 / 损坏文件

### 恢复流程

- 一键恢复完整备份
- 增量 / 差异链自动还原：先恢复基准完整备份，再按顺序覆盖较新文件
- 支持恢复到任意目录

### 定时调度

- 每小时 / 每天 / 每周 / 每月 / 仅一次
- 后台调度器每分钟检查到期任务

### 任务管理

- 优先级队列：低 / 普通 / 高 / 紧急
- 并发控制与取消令牌
- 实时进度：百分比、当前文件、速度、文件计数

### 日志与错误处理

- 线程安全文件日志，实时显示到 UI
- 全流程 try/catch + 取消令牌
- 数据/日志默认存于 `%LocalAppData%\WinBackupStudio\`

---

## 界面预览

- **Mica 半透明背景** + 圆角窗口
- **Segoe UI Variable** 字体
- 暗色主题导航栏 + 卡片式布局
- Fluent 风格下拉框、按钮、输入框
- 自定义应用图标（三本书设计）

### 页面

| 页面 | 功能 |
|------|------|
| 仪表板 | 任务概览、进度监控、快捷操作 |
| 新建任务 | 配置源/目标、备份类型、加密、压缩 |
| 恢复 | 选择归档、验证、一键恢复 |
| 计划 | 管理定时备份任务 |
| 日志 | 实时查看运行日志 |
| 设置 | 主题、并发数、日志级别 |
| 帮助 | 内置 9 章使用指南 |

---

## 技术栈

- **语言**：C# 12
- **框架**：.NET 8.0 (`net8.0-windows10.0.19041.0`)
- **UI**：WPF (Windows Presentation Foundation)
- **目标平台**：Windows 11（21H2 及以上）/ Windows 10 (19041+)
- **架构**：x64
- **DPI**：PerMonitorV2

---

## 项目结构

```
BackupTool/
├── Core/                   核心引擎
│   ├── BackupEngine.cs       备份核心（完整/增量/差异/选择性）
│   ├── CompressionHelper.cs  ZIP 压缩 + AES-256 加密
│   ├── BackupVerifier.cs     清单校验 + SHA-256 深度验证
│   ├── RestoreEngine.cs      恢复引擎（含增量链自动还原）
│   ├── Scheduler.cs          定时调度器
│   ├── Logger.cs             线程安全日志
│   └── AppPaths.cs           可写目录解析
├── Services/               服务层
│   ├── BackupOrchestrator.cs  优先级队列 / 并发 / 取消
│   └── JobRepository.cs       任务持久化
├── Models/                 数据模型
│   ├── BackupJob.cs           备份任务定义
│   ├── AppSettings.cs         应用设置
│   └── Enums.cs               枚举类型
├── ViewModels/             MVVM ViewModel
├── Views/                  视图（7 个页面）
├── Interop/Win11.cs        DWM Mica / 圆角 / 深色标题栏 P/Invoke
├── Resources/              样式与图标
│   ├── Styles.xaml            Win11 视觉语言
│   ├── app.png / app.ico      应用图标
├── App.xaml(.cs)           应用入口
├── MainWindow.xaml(.cs)    主窗口外壳
└── BackupTool.csproj       项目文件
```

---

## 快速开始

### 环境要求

- Windows 10 19041+ 或 Windows 11
- .NET 8 Desktop Runtime（运行框架依赖版本时需要）

### 方式一：直接下载

1. 下载 [Releases](../../releases) 中的 `WinBackupStudio-v1.0.0-win-x64.zip`
2. 解压后双击 `WinBackupStudio.exe` 运行
3. 首次启动会自解压到临时目录（约 1-2 秒），之后启动正常

### 方式二：从源码构建

```bash
git clone <repository-url>
cd 新建文件夹\ \(3\)
dotnet build WinBackupStudio.slnx -c Release
```

### 发布为单文件

```bash
dotnet publish BackupTool/BackupTool.csproj -c Release -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -o publish
```

---

## 使用指南

### 创建第一个备份任务

1. 打开应用，点击左侧导航栏的 **新建任务**
2. 填写任务名称
3. 添加备份源（文件或文件夹）
4. 选择备份目标目录
5. 选择备份类型（完整 / 增量 / 差异）
6. 可选：设置加密口令、压缩级别
7. 点击 **创建并运行** 或 **仅创建**

### 设置定时备份

1. 进入 **计划** 页面
2. 选择已有任务
3. 设置调度频率（每小时 / 每天 / 每周 / 每月 / 仅一次）
4. 保存

### 验证备份完整性

1. 进入 **恢复** 页面
2. 选择备份归档
3. 点击 **验证**
4. 查看校验结果（清单匹配 / SHA-256 深度校验）

### 恢复备份

1. 进入 **恢复** 页面
2. 选择要恢复的归档（增量/差异备份会自动加载完整链）
3. 选择恢复目标目录
4. 点击 **恢复**

---

## 数据存储位置

| 类型 | 默认路径 | 回退路径 |
|------|----------|----------|
| 配置/任务 | `%LocalAppData%\WinBackupStudio\` | exe 旁 `portable\` |
| 日志 | `%LocalAppData%\WinBackupStudio\logs\` | exe 旁 `portable\logs\` |
| 备份归档 | 用户在任务中指定的目录 | — |

当默认目录不可写时，自动回退到便携模式（exe 旁的 `portable\` 目录）。

---

## 安全说明

- 加密使用 AES-256-CBC，密钥通过 PBKDF2-SHA256 从用户口令派生（100,000 次迭代）
- 口令不落盘、不记录到日志
- 每个加密归档使用随机 salt 和 IV
- SHA-256 用于文件完整性校验

---

## 系统要求

| 项目 | 要求 |
|------|------|
| 操作系统 | Windows 10 19041+ / Windows 11 21H2+ |
| 架构 | x64 |
| 运行时 | .NET 8 Desktop Runtime（框架依赖版需要；自包含版无需） |
| 磁盘空间 | 100 MB（程序） + 备份目标空间 |

---

## 许可证

MIT License

---

## 致谢

- [Segoe UI Variable](https://learn.microsoft.com/zh-cn/windows/apps/design/downloads/) — Windows 11 系统字体
- [Segoe Fluent Icons](https://learn.microsoft.com/zh-cn/windows/apps/design/style/segoe-fluent-icons-font) — Fluent 图标字体
- [.NET 8](https://dotnet.microsoft.com/) — 运行时与 SDK
- [WPF](https://github.com/dotnet/wpf) — UI 框架

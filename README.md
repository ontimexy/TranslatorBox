<div align="center">
  <img src="assets/app_icon.png" alt="翻译框 TranslatorBox Logo" width="128" height="128" />
  <h1>翻译框 · TranslatorBox</h1>
  <p><b>轻量、极简、零浏览器壳的 Windows 实时游戏与屏幕翻译器</b></p>
  <p>中 / 英 / 日全向互译 · 内置 RapidOCR 三语离线识图 · 11.3 万本地词库 · 日语活用还原 · 鼠标侧键单手框选</p>

  <p>
    <a href="https://github.com/ontimexy/TranslatorBox/releases/latest"><img src="https://img.shields.io/github/v/release/ontimexy/TranslatorBox?style=flat-square&color=2480FF" alt="Release" /></a>
    <img src="https://img.shields.io/badge/Platform-Win7%20%7C%20Win8%20%7C%20Win10%20%7C%20Win11%20(x64)-6E6BF5?style=flat-square" alt="Platform" />
    <img src="https://img.shields.io/badge/Runtime-%E7%BA%AF%E5%8E%9F%E7%94%9F%20.NET%20%E9%9B%B6%E6%B5%8F%E8%A7%88%E5%99%A8%E5%A3%B3-9466EE?style=flat-square" alt="Zero Electron" />
    <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-DE6477?style=flat-square" alt="MIT License" /></a>
  </p>

  <p>
    <a href="https://github.com/ontimexy/TranslatorBox/releases/latest"><b>⬇️ 下载免安装绿色便携版 / Download Portable Release (Win7–Win11 x64)</b></a>
  </p>
</div>

> **English Summary:** **TranslatorBox** is an ultra-lightweight, zero-Electron native Windows overlay translator (~330 KB exe) built for PC games and screen reading (EN / JA / ZH). Features **auto-detected Chinese / English / Japanese UI** (1-click switch in Settings), built-in **RapidOCR** fallback (no Windows language pack required), **113,000+ offline dictionary entries** with Japanese verb deinflection, **inline live-edit re-translation**, and **global mouse side-button box selection** (`Ctrl` by default). Just unzip [**the latest Release**](https://github.com/ontimexy/TranslatorBox/releases/latest) and run!

---

## 界面预览 / Screenshots

<p align="center">
  <img src="assets/preview_cards.png" alt="极简圆角悬浮条与实时改字翻译卡片（黑/白双主题）" width="100%" />
</p>
<p align="center">
  <sub>顶部悬浮控制条（中/英/日三语界面 · 黑/白双主题） · 框选整句实时改字重译 · 日语活用自动还原与假名读音</sub>
</p>

<p align="center">
  <img src="assets/preview_settings.png" alt="黑/白双主题苹果风多层圆角设置界面（中/英/日一键切换）" width="100%" />
</p>
<p align="center">
  <sub>苹果风多层圆角卡片设置页（左侧：黑色模式 · 简体中文｜右侧：Light Mode · English UI，支持一键切换 中 / EN / 日）</sub>
</p>

---

## 为什么做「翻译框」？

玩海外独立游戏、文字冒险（如《Pentiment》、日系 RPG、视觉小说）或浏览外文资料时，很多翻译器要么是几百 MB 的 Electron 浏览器壳、常驻吃几百兆内存拖慢游戏，要么配置极其繁琐、换台电脑就报“缺日语 OCR 语言包”。

**「翻译框」用纯原生 C# 编写，主程序仅 ~330 KB**，追求**极致低内存不卡游戏 + 苹果风极简多层圆角卡片 + 真正解压即用**：

- **零配置、免装系统语言包**：后端采用「系统 OCR 优先 + 内置原生 RapidOCR 懒加载兜底」双引擎路由——Win10/11 清晰横排走系统 OCR 6ms 极速出字（0 额外内存），**别人电脑没装日语包或遇到 Win7 / 竖排日文 / 复杂游戏字体时自动无感切内置 RapidOCR**，空闲 90 秒自动卸载释放内存。
- **11.3 万离线大词库 + 日语活用自动还原**：内置 **58,000+ 英汉词库** 与 **55,000+ 日汉词库（含假名读音）** + Yomitan 风格日语动词/形容词多层活用还原（`調べていました`、`信じられない`、`守りたい` 等悬停或框选直接还原原型与释义），断网 1ms 秒查。
- **卡片内直接改字、加词、删词实时重译**：OCR 偶有认错字或少框一个词？直接在翻译卡片顶部的原文框修改、增删字词，停顿 0.4 秒（或按 `Enter`）自动实时重译——删到单个词自动查词典，加词成句自动切整句翻译。
- **全局任意按键 & 鼠标侧键单手框选**：默认按住 **`Ctrl` + 左键拖拽** 框选，也支持在设置里直接按下**鼠标侧键1 / 侧键2 / 鼠标中键**或键盘任意单键完成全局绑定（并自动拦截侧键误触浏览器后退）。
- **独立「悬停查词」开关 (`F6`)**：需要看单词时一键开启，不需要时关闭彻底零打扰、待机 0% CPU。
- **纯原生苹果风极简卡片 + 黑/白流光双主题 + 60fps 开机动画**：多层圆角矩形卡片配羽化柔光阴影与半透明浮层滚动条，支持 Win7 SP1 / Win8 / Win10 / Win11 64 位。

---

## 快速上手（普通用户）

1. 前往 [**Releases 最新版本**](https://github.com/ontimexy/TranslatorBox/releases/latest) 下载 **`翻译框_Portable.zip`**（约 39 MB，解压后约 56 MB，已包含内置 RapidOCR 三语模型与 11.3 万离线词库）。
2. **完整解压**到任意文件夹，双击 **`翻译框.exe`** 即可运行（无需安装 Python、Node.js 或 Windows 日语语言包）。
3. **常用操作**：
   - **按住 `Ctrl`（或自定义鼠标侧键）+ 左键拖拽**：框选单词、词组或整段台词，松手即译；
   - **直接在翻译卡片顶部原文框修改 / 增删词**：自动实时重译；
   - **按 `F6` 或点顶部「悬停」**：独立开关鼠标悬停查词；
   - **点主界面 `×`**：安静收起到系统托盘，随时按 **`F10`** 或单击托盘图标呼出。

---

## 默认快捷键（均可在设置中自定义键盘键或鼠标侧键）

| 默认按键 | 功能 |
| :--- | :--- |
| **按住 `Ctrl` + 左键拖拽** | 框选单词或整句翻译（支持自定义为鼠标侧键1/2、中键或任意单键） |
| **`F6`** | 独立开启 / 关闭悬停单词翻译 |
| **`F10`** | 显示 / 隐藏顶部悬浮控制条 |
| **`F2`** | 进入 / 取消一键框选模式 |
| **`F7`** | 循环切换中 / 英 / 日翻译方向 |
| **`F9`** | 立即扫描整屏并短暂闪框提示 |
| **`F8`** | 暂停 / 恢复翻译框 |
| **`Esc` 或 鼠标右键** | 取消正在进行的框选 |

---

## 架构与从源码编译（开发者）

项目采用清晰的**前后端分层目录**，后端零 UI 依赖，前端纯原生 GDI+ / DWM 硬件圆角绘制：

```text
├── build.ps1                      # 零外部工具链，直接调用系统内置 csc.exe 一键编译
├── assets/                        # 独立圆角矢量图标 (app.ico / app_icon.png)
├── data/                          # 游戏核心词库 JSON（完整 11.3 万 TSV 词库见 Release）
└── src/
    ├── Program.cs                 # 协调入口、托盘与全套自动化 --self-test 回归自测
    ├── backend/                   # 纯后端引擎（零 UI 耦合）
    │   ├── OcrService.cs          # 双引擎智能路由（WinRT OCR 优先 + RapidOCR 兜底择优）
    │   ├── WinRtOcrBackend.cs     # 隔离的 Win10/11 WinRT OCR 后端（Win7/8 零依赖不崩溃）
    │   ├── RapidOcrEngine.cs      # 内置原生 RapidOCR 懒加载与 90s 空闲卸载调度器
    │   ├── ScreenCapture.cs       # 暗底反色锐化 + Bradley 积分图局部自适应二值化
    │   ├── DictionaryService.cs   # 离线大词库索引与防抖缓存
    │   ├── JapaneseDeinflector.cs # Yomitan 风格日语动词/形容词多层活用还原引擎
    │   ├── TranslationService.cs  # 免费双源对冲竞速 + OpenAI/DeepSeek/Gemini/AI 视觉识图
    │   ├── OfflineNmtService.cs   # 可选纯 CPU 本地 ONNX 离线整句翻译桥接
    │   ├── GlobalInputHook.cs     # 无锁低开销全局键鼠钩子（支持鼠标侧键拦截）
    │   ├── NativeMethods.cs       # RtlGetVersion / DWM / UpdateLayeredWindow Win32 封装
    │   └── Models.cs              # 配置模型与 HotkeySpec 解析器
    └── frontend/                  # 纯原生苹果风极简前端 UI
        ├── AppleTheme.cs          # 黑 / 白双流光渐变色板、柔光阴影与 Win7 字体/圆角兼容
        ├── AppleControls.cs       # 嵌套圆角卡片、胶囊开关、滑块、键帽录制控件与菜单渲染
        ├── MiniHudForm.cs         # 顶部极简圆角悬浮控制条
        ├── TooltipForm.cs         # 双层圆角翻译卡片（支持原文实时编辑与 IME 输入）
        ├── SettingsForm.cs        # 多层圆角卡片设置界面（透明浮层滚动条）
        ├── OverlayForm.cs         # 屏幕取景角标与拖拽框选高亮层
        ├── SplashAnimator.cs      # 60fps 每像素透明分层开机动画
        └── UiStrings.cs           # 简体中文 / English / 日本語 三语界面本地化资源
```

### 一键编译（无需安装 Visual Studio）
在任意 Windows 10/11（自带 .NET Framework 4.x `csc.exe`）下直接运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\翻译框.exe --self-test
```

---

## 致谢与开源许可

- 内置离线识图引擎基于 [RapidOCR-json](https://github.com/hiroi-sora/RapidOCR-json) 与 [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR)
- 离线词库整合自 [ECDICT](https://github.com/skywind3000/ECDICT)、[jmdict-cn](https://github.com/zzhuxiaojun-glitch/jmdict-cn) 与 [Japanese-Chinese-thesaurus](https://github.com/lxl66566/Japanese-Chinese-thesaurus)
- 本项目源码基于 **MIT License** 开源，欢迎 Star、Fork 与提 Issue！

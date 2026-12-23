# Clothesline · 晾衣绳

A Windows window manager that lets you hang windows at the top of your screen and pull them into a workspace when you need them.

把暂时不用的窗口挂到屏幕上方，需要时再拉下来。每个衣架可放 1–4 扇窗口，四个衣架可以分别用来写代码、查资料、开会或听音乐。

**[下载 v2.44 · Windows x64 便携版](https://github.com/logeek404/Clothesline/releases/download/v2.44/Clothesline-v2.44-win-x64-portable.zip)** · [Release 说明](https://github.com/logeek404/Clothesline/releases/tag/v2.44) · [MITNC-1.0](LICENSE)

[![拖宽左窗和右窗看邻窗回弹，再切到三列拉伸中间窗。点击在 YouTube 观看完整演示](docs/media/demo.gif)](https://youtu.be/wX-yyH2Lev0)

<table>
  <tr>
    <td><a href="https://youtu.be/wX-yyH2Lev0"><img src="docs/media/youtube.jpg" width="192" alt="Hang Your Windows · Clothesline"></a></td>
    <td><a href="https://youtu.be/wX-yyH2Lev0"><strong>▶ 在 YouTube 观看 36 秒完整演示</strong></a><br><br>
    <a href="docs/media/clothesline.zh-CN.srt">中文字幕</a> · <a href="video/PRODUCT.md">操作详解</a> · <a href="docs/HISTORY.md">版本记录</a></td>
  </tr>
</table>

## 第一次使用

1. 下载上方的便携 ZIP，解压到可写目录，双击 `Clothesline.exe`。**v2.44 启动时需要管理员权限**，Windows 可能要求确认或输入管理员凭据。便携版已包含 .NET 桌面运行时。GitHub 自动生成的 Source code 压缩包供开发使用。
2. **启动时，晾衣绳会把主屏上可管理的窗口最小化，挂到顶部。** 左边是应用，右边是待用窗口。将卡片拉到桌面，用高亮区域选择位置。
3. 想腾出空间时，把窗口标题栏拖到绳上。临时加入第四窗再收起，原三扇窗会恢复之前的位置和尺寸。若手动改过四窗布局，则保留最新布局。
4. 通过衣架的「··· → 退出并恢复原窗口」正常退出。程序会尝试恢复接管前的窗口状态。衣架名称和颜色保存在程序旁的 `workspaces.json`。分组和布局历史只在本次运行中保留。

## 常用操作

| 操作 | 效果 |
| --- | --- |
| 悬停左侧应用图标 | 选择待用窗口。点预览右上角的 × 可请求关闭整扇窗口 |
| 右键单击应用图标 | 查看应用菜单、可用的最近项目与快捷任务 |
| 拖动窗口或边框 | 邻窗让位，尽量保留间距并满足最小尺寸 |
| 按住 Ctrl 拖到窗口主体 | 两扇窗口互换位置和尺寸 |
| 按住 Ctrl 拖到缝隙或边缘 | 插入一行或一列，或沿边缘分割。先松开鼠标再松 Ctrl |
| 双击上边框 | 在邻窗之间撑满可用空间，再次双击还原 |
| Ctrl + Shift + J / K | 向两个方向轮换当前衣架里的窗口 |
| Ctrl + Shift + H / L | 切换到上一个或下一个衣架 |

## v2.44

- 晾衣绳请求管理员权限，以便管理高权限窗口。从绳上打开应用和文档时，由桌面资源管理器负责启动，避免普通应用跟随提权。
- 修复右键 Edge 或 Chrome 新建窗口后被自动收起的问题。即使新窗口没有立即获得焦点，也会加入当前衣架。已有四窗时会提示选择替换区域。
- 升级前请从「···」退出旧版。如需保留衣架名称和颜色，把旧目录中的 `workspaces.json` 复制到新版 EXE 旁。

## v2.42

- 微信主窗口在当前衣架上时，识别到的图片查看器等附加窗口可浮在原布局上方。四窗满员时也不占新位置。
- 应用图标支持右键菜单。可显示 Spotify 最近播放、Chrome 和 Edge 的部分任务，以及系统提供的部分最近文件。实际条目取决于系统与应用。
- 预览右上角的 × 只请求关闭该窗口，应用可以提示保存或取消关闭。浏览器窗口包含其中的全部标签页。

## 范围和限制

- 主要管理当前 Windows 桌面的主屏普通窗口。应用自绘标题栏、特殊最小尺寸和不同的进程权限可能影响操作。切换显示器或缩放比例后建议重启。
- 控件使用中文。演示使用 V2.44 及受控样例窗口，浏览器和聊天内容均为演示数据，时间与鼠标指示经过后期处理。
- 便携版包含 .NET 8.0.34 桌面运行时。[微软已结束 .NET 8 支持](https://dotnet.microsoft.com/zh-cn/download/dotnet/8.0)。此版本未进行代码签名。

## 从源码构建

使用 Windows、.NET 8 SDK 和 PowerShell。在项目根目录执行以下命令。

```powershell
dotnet build Clothesline.csproj -c Release
dotnet .\bin\Release\net8.0-windows\Clothesline.dll --geometry
```

几何自检结果写入 `geometry.log`。如需生成 Windows x64 便携版，运行 `.\Publish-Portable.ps1`，成品和 SHA-256 校验文件会写入 `dist`。部分 `qa` 交互测试会操作鼠标、键盘和窗口，建议只在专用测试桌面执行。

## License

Copyright © 2026 logeek404. Source available under the [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE), based on [the-shop/mitnc](https://github.com/the-shop/mitnc). The license excludes Anthropic and other parties defined in Section 2. See the full terms before redistributing. Third-party runtime components retain their own licenses in `Runtime-Notices.txt`.


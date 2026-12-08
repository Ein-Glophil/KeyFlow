# 编译与自检

```bat
git clone https://github.com/Ein-Glophil/KeyFlow.git
cd KeyFlow
build.cmd
```

只依赖系统自带的 .NET Framework 编译器（`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`），不需要 Visual Studio / .NET SDK。

源码在 `src\`：

| 文件 | 作用 |
| --- | --- |
| `Native.cs` | Win32 互操作（全局键盘钩子、窗口样式、热键、托盘 API） |
| `Json.cs` | 轻量 JSON 解析 / 写出 |
| `Model.cs` | 配置模型、主题、颜色工具、配置与多配置读写 |
| `Layouts.cs` | 固定布局生成（8K、108K、脚键等） |
| `KeyEngine.cs` | 低级键盘钩子：按下状态、单键计数、整体 KPS / 总计、历史读写 |
| `RainSystem.cs` | 键流粒子（上浮横条） |
| `OverlayWindow.cs` | 透明置顶悬浮窗 + 自绘渲染 |
| `TrayIcon.cs` | 自写托盘图标（`Shell_NotifyIcon`，带失败日志） |
| `HandleWindow.cs` | 右上角小方块（点菜单 / 拖动悬浮窗） |
| `EditorWindow.cs` | 布局编辑器（画布 + 属性面板 + 多配置） |
| `NewProfileDialog.cs` | 新建配置 / 文字输入弹窗 |
| `SelfTest.cs` | 离线渲染与回归自检 |

自检命令（不影响正在运行的实例）：

```bat
KeyFlow.exe --render out.png 8K          :: 渲染悬浮窗外观
KeyFlow.exe --render-ui ui.png 1180      :: 渲染整个编辑器
KeyFlow.exe --render-editor ed.png 8K    :: 只渲染编辑画布
KeyFlow.exe --selftest-canvas            :: 画布扩容逻辑
KeyFlow.exe --selftest-reopen            :: 编辑器关闭后可再次打开
KeyFlow.exe --selftest-mouse             :: 鼠标键映射与计数
KeyFlow.exe --selftest-history           :: 历史计数读写
KeyFlow.exe --selftest-profiles          :: 多配置增删改
```
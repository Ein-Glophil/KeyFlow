# 配置文件与文件说明

## 配置文件

`keyflow.json` 与 exe 同目录，删掉即恢复默认（8K 布局）。旧版 `keyoverlay.json` 会在启动时自动改名迁移过来（日志也换成了 `keyflow.log`）。

```json
{
  "layout": "8K",
  "scale": 1.0,
  "opacity": 1.0,
  "gridStep": 8,
  "snap": true,
  "bootFlash": true,
  "profile": "默认",
  "windowX": -1.7976931348623157E+308,
  "windowY": -1.7976931348623157E+308,
  "theme": {
    "bg": "#B81A1F26", "bgPressed": "#FF38E1B0",
    "border": "#33FFFFFF", "borderPressed": "#FF8CFFE1",
    "text": "#FFFFFFFF", "textPressed": "#FF08140F",
    "count": "#FFA9B7C6", "kps": "#FF7FE8C4",
    "radius": 12, "fontScale": 0.4
  },
  "rain": { "enabled": true, "speed": 420, "size": 4, "opacity": 1.0,
            "life": 1.0, "drift": 30, "max": 20000, "color": "" },
  "nodes": [
    { "type": "key", "x": 0, "y": 0, "w": 64, "h": 64, "vk": 65, "label": "A",
      "showCount": true },
    { "type": "stats", "x": 0, "y": 96, "w": 260, "h": 44, "vk": 0,
      "label": "", "prefix": "" }
  ]
}
```

字段说明：

| 字段 | 说明 |
| --- | --- |
| `layout` | 布局名（新建配置时用；手改后不会自动重排节点） |
| `scale` | 整体缩放，决定悬浮窗大小 |
| `opacity` | 窗口不透明度 0.15–1.0 |
| `gridStep` / `snap` | 编辑器网格步长与吸附开关 |
| `bootFlash` | 启动扫一遍动画 |
| `profile` | 当前配置名（对应 `profiles\<名字>.json`） |
| `windowX/windowY` | 悬浮窗位置；为极小值表示自动放到屏幕底部居中 |
| `vk` | Windows 虚拟键码：A=65、S=83、D=68、F=70、J=74、K=75、L=76、分号=186；鼠标左=1、右=2、中=4、侧键1=5、侧键2=6 |
| `nodes[].type` | `key` 普通按键，`stats` 统计条 |
| `nodes[].showCount` | 键下方是否显示计数 |
| `showStatsKps/showStatsTotal/prefix` | 统计条的三段内容开关与前缀 |
| 颜色字段 | 留空即继承 `theme`；支持 `#AARRGGBB`、`#RRGGBB` |

### 键流特效（rain）

按下某个键时，从该键顶部冒出一道横向小圆角条（宽 = 键宽 × 0.72，高 = 键高 × 0.18，颜色取主题「按下边框色」），匀速向上飘 **4 个键高** 后在顶端淡出。

- 按一下 → 冒一条；松开 → 立刻停止生成，已经出来的继续飘完
- 按住不放 → 每隔约 13ms 补一条，首尾相接形成一条连续长条往上走
- 没有横向随机偏移：同一次按下的条严格对齐在键的正中
- 同时在响的键越多，往上飘的条越密，看起来就是一片一片的「键雨」
- `rain.color` 覆盖颜色（留空=主题按下边框色）；`rain.life` 是飘完 4 键高所需秒数（越小越快）；`rain.opacity` 整体透明度；`rain.max` 同时在场条数上限
- 旧配置里的 `speed / size / drift` 仍能读入，但当前算法用不到


## 文件说明

| 文件 | 说明 |
| --- | --- |
| `KeyFlow.exe` | 主程序（配置、日志都在它旁边） |
| `keyflow.json` | 当前配置 |
| `profiles\*.json` | 多套配置，一个文件一套 |
| `keystats.json` | 历史计数（别发给别人） |
| `keyflow.log` | 启动/热键/钩子/托盘/异常日志，出问题先看它 |
| `crash.log` | 未捕获异常堆栈 |
| `run.cmd` | 双击启动 |
| `update.cmd` | 新旧 exe 换版用（等旧进程退出再替换） |
| `CHANGELOG.md` | 版本更新记录 |
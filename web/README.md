# Jellyfin 前端开发

Jellyfin 的 Bangumi 插件配置入口加载 `<jellyfin-plugin-bangumi>`。页面使用开放的 Shadow DOM 隔离样式，通过 `--jf-*` 变量继承主题，并复用宿主的 `ApiClient`、`Dashboard` 和 Material Icons。Emby 有独立的页面资源。 [Jellyfin 前端入口](src/main.ts) · [Emby 前端资源](../Emby.Plugin.Bangumi/Configuration/)

## 单独预览

使用 Node.js 22.12 或以上版本及 npm。以下命令在仓库根目录执行。

```sh
npm --prefix web ci
npm --prefix web run dev
```

打开 <http://127.0.0.1:8765/test/preview.html>。预览注入模拟 API，可手动切换主题、重新挂载及运行页面内的回归检查。预览页还会注入干扰样式，用于检查 Shadow DOM 的隔离。先运行 `npm --prefix web run build`，然后用 `?production` 打开预览，可检查构建后的 bundle。

## 在 Jellyfin 内热重载

先按[本地调试环境](../docs/本地调试环境.md)安装 Debug 插件，再用上面的命令启动 Vite。给 Jellyfin **服务端进程**设置以下环境变量，Rider 可在运行配置的环境变量里填入同一个值。

```sh
export BANGUMI_WEB_DEV_SERVER=http://127.0.0.1:8765
```

重启 Jellyfin，在正常的插件设置页使用真实宿主接口。浏览器直接从 Vite 加载前端源码，文件变化时刷新页面，未保存的表单修改可能丢失。改 C# 仍需重新构建和重启。Debug 模式移除环境变量后会重新使用内嵌 bundle，Release 模式始终使用内嵌 bundle。 [开发入口](pages/development.js)

跨设备联调时，开发服务器地址必须从浏览器可达。用 `npm --prefix web run dev -- --host 0.0.0.0` 监听局域网，并在 **Vite 进程**设置 `BANGUMI_JELLYFIN_ORIGIN` 为 Jellyfin 页面的准确 origin，例如 `http://192.168.1.10:8096`。HTTPS 的 Jellyfin 页面需要 HTTPS 的开发服务器。 [Vite 配置](vite.config.ts)

## 构建与检查

```sh
npm --prefix web run lint
npm --prefix web run format:check
npm --prefix web run build
npm --prefix web test
```

`build` 先运行 TypeScript 类型检查，再用 Vite 生成 `dist/bangumi.js`。也可用 `npm --prefix web run typecheck` 单独检查类型。Oxlint 将警告按失败处理，Oxfmt 约束格式。生成的 bundle、依赖和 npm 锁文件在格式检查范围之外。 [npm 脚本](package.json) · [格式配置](.oxfmtrc.json)

.NET 构建可自动准备并嵌入该 bundle。CI 会先构建前端，随后给 .NET 测试和发布传入 `-p:SkipWebBuild=true` 复用现有文件。安装后的插件从 Jellyfin 的 `configurationpage?name=Plugin.Bangumi.Configuration.Script` 资源入口加载脚本。 [嵌入规则](../Jellyfin.Plugin.Bangumi/Jellyfin.Plugin.Bangumi.csproj) · [CI 配置](../.github/workflows/build.yml)

## 源码入口

| 文件                                                                   | 职责                                                 |
| ---------------------------------------------------------------------- | ---------------------------------------------------- |
| [pages/](pages/)                                                       | 设置和旧版工具路由的资源入口                         |
| [main.ts](src/main.ts)                                                 | 自定义元素注册、页面挂载与生命周期                   |
| [host.ts](src/host.ts)                                                 | 宿主 API、对话框、过期请求的失效处理                 |
| [settings.html](src/settings.html)、[controller.ts](src/controller.ts) | 设置表单和账号、离线数据、媒体库等交互               |
| [configuration.ts](src/configuration.ts)                               | 合并已编辑字段，保留设置页面未展示的配置             |
| [user-settings.ts](src/user-settings.ts)                               | 普通用户账号设置入口及相应组件                       |
| [tools/index.ts](src/tools/index.ts)、[tool.ts](src/tools/tool.ts)     | 工具目录、详情挂载和共用的执行状态与反馈             |
| [navigation-state.ts](src/navigation-state.ts)                         | 保留 Jellyfin 路由参数和历史状态，记录插件分区及工具 |

设置行保留同一表单树里的原生控件。复用 `<bangumi-checkbox>`、`<bangumi-button>` 和 `<bangumi-select>` 时，应保留控件的 ID、标签关联、`disabled` 和原生事件。用 `aria-label` 为纯图标按钮提供名称。代码设置自定义选择器关联的原生值后，调用组件的 `refresh()` 更新视图。 [组件](src/components/)

## 工具和媒体库

打开工具详情会在 Jellyfin 的 hash 路由中设置 `module=tools` 和对应的 `tool`，例如 `missing-title` 或 `episode-subject-mismatch`。刷新和前进、后退会恢复工具页面，具体的扫描由用户在工具内启动。

「检查剧集与季度的条目关系」通过带 Jellyfin 请求头的 `fetch` 读取 SSE。进度事件携带累计数量和新增行，收到 `complete` 才算成功。停止扫描、离开工具或隐藏宿主页面会中止请求。已经取得的结果可以在原工具页面继续查看。 [事件流读取](src/tools/event-stream.ts) · [关系检查前端](src/tools/episode-subject-mismatch.ts)

「媒体库」按 20 项分页。进入系列后单独读取其物理目录。配置与预览请求传入所属系列 ID。目录编号预览读取已入库的样本后在浏览器重算偏移，只有重新取样时再次请求服务端。 [媒体库接口](../Jellyfin.Plugin.Bangumi/Tools/MediaLibrary/Controller.cs) · [编号预览](src/components/episode-preview.ts)

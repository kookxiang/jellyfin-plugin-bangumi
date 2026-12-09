# Bangumi 元数据插件

[![Jellyfin Plugin](https://github.com/kookxiang/jellyfin-plugin-bangumi/actions/workflows/build.yml/badge.svg)](https://github.com/kookxiang/jellyfin-plugin-bangumi/actions/workflows/build.yml)

为 Jellyfin 和 Emby 提供 [Bangumi](https://bgm.tv) 元数据和图片，并支持将播放状态同步到已绑定的 Bangumi 账号。

![Jellyfin 插件配置页](https://github.com/user-attachments/assets/1d1bdfd9-a932-4bf5-9b0a-ec15a1aed3a0)

## 下载与版本

- [GitHub 稳定版](https://github.com/kookxiang/jellyfin-plugin-bangumi/releases/latest)
- [CI 构建](https://github.com/kookxiang/jellyfin-plugin-bangumi/releases/tag/ci)

当前分支的 Jellyfin 插件面向 Jellyfin 12，安装时请选择与服务端版本兼容的插件包。Jellyfin 10.11 可使用最后一个为该系列保留的稳定版本。 [依赖版本](Directory.Packages.props) · [1.7.7 兼容性说明](https://github.com/kookxiang/jellyfin-plugin-bangumi/releases/tag/1.7.7)

## Jellyfin 安装

### 通过插件库安装

在 Jellyfin 的「控制台 → 插件 → 存储库」添加以下任一地址，再到插件目录安装 **Bangumi**。安装完成后重启 Jellyfin。

| 存储库 | 地址 |
| --- | --- |
| GitHub Pages | <https://kookxiang.github.io/jellyfin-plugin-bangumi/repository.json> |
| Cloudflare Pages | <https://jellyfin-plugin-bangumi.kookxiang.dev/repository.json> |

镜像旧地址 `jellyfin-plugin-bangumi.pages.dev` 可迁移到上表的 Cloudflare Pages 地址。

### 手动安装

从 Release 下载适配的 `Jellyfin.Plugin.Bangumi.zip`，将整包内容解压到 Jellyfin 数据目录下的 `plugins/Bangumi/`，再重启服务。包内包含插件、运行依赖和 `meta.json`。

在媒体库的元数据和图片来源中启用 Bangumi，按需要调整来源优先级。需要同步播放状态时，在插件「账号」页绑定 Bangumi。 [插件设置与工具](docs/插件设置与工具.md)

## Emby 安装

Emby 使用独立的插件 DLL，要求 Emby 4.9.0.33 或以上版本。从 Release 下载 `Emby.Plugin.Bangumi.dll`，复制到 Emby 数据目录的 `plugins/` 后重启服务。Emby 使用自己的配置界面，以下 Jellyfin 设置页的路径以 Jellyfin 为准。

## 文档

| 主题 | 内容 |
| --- | --- |
| [插件设置与工具](docs/插件设置与工具.md) | 账号绑定、网络、目录配置、离线数据库、缺失和待播占位、排错工具 |
| [剧集获取逻辑](docs/剧集获取逻辑.md) | 三种解析器的配对策略、季号推断、特典和标题回退 |
| [集数获取逻辑](docs/集数获取逻辑.md) | 编号提取、偏移、显示集号和媒体库预览 |
| [本地调试环境](docs/本地调试环境.md) | 构建、安装、启动 Jellyfin、热重载和运行测试 |
| [Web 前端开发](web/README.md) | 独立预览、真实 Jellyfin 联调、组件和工具路由 |

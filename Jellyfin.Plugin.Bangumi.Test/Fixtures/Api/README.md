# 离线 Bangumi API 测试数据

使用共享测试容器的用例通过 `ServiceLocator` 注入 `MockedBangumiApi`。`FixtureHttpMessageHandler` 在 HTTP 层回放本目录的内嵌响应，测试仍会执行实际的反序列化、缓存、分页、搜索和元数据映射。部分用例会注入自己的 HTTP 响应，以验证刷新等有状态场景。 [测试依赖注册](../../Util/ServiceLocator.cs) · [回放实现](../../Mock/FixtureHttpMessageHandler.cs)

回放仅接受 `https://api.bgm.tv`。缺失的数据会立即抛出异常，并在程序集清理时再次检查，防止 Provider 捕获异常后掩盖遗漏。测试数据目录与本机 Jellyfin 数据、离线档案和账号绑定隔离。

## 添加或修改测试响应

| 字段 | 内容 |
| --- | --- |
| `Request` | HTTP 方法、一个空格、`PathAndQuery`、换行和请求正文。GET 请求正文为空，仍保留最后的换行。 |
| `Status` | HTTP 状态码。错误响应也可用于测试。 |
| `Body` | 作为字符串保存的原始响应正文。 |
| `Location` | 重定向地址，普通响应填 `null`。 |

文件名为 `Request` 的 UTF-8 SHA-256 小写十六进制值加 `.json`。保留实际查询参数顺序和 POST 正文的序列化格式。缺少响应时，测试会打印请求和所需文件名。新增场景可以编写合成响应，或取公开 API 的固定样本。用例应明确断言依赖的行为。项目会自动嵌入目录内匹配的 JSON 文件。 [测试项目](../../Jellyfin.Plugin.Bangumi.Test.csproj)

例如，下面的命令可计算单集 GET 响应的文件名主体。

```sh
printf 'GET /v0/episodes/1740476\n' | shasum -a 256
```

完整测试命令及离线重跑方式见[运行自动化测试](../../../docs/本地调试环境.md#运行自动化测试)。

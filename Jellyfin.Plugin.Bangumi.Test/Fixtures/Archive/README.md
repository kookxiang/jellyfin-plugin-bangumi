# 离线档案测试数据

这些 JSON Lines 文件使用合成 ID 和文本。主条目是 `10`，续集是 `20`。数据包含稀疏 ID、UTF-8 中文和非连续角色排序，用于验证实体及关系索引。

| 文件 | 测试覆盖 |
| --- | --- |
| `subject.jsonlines`、`episode.jsonlines`、`character.jsonlines`、`person.jsonlines` | 条目、剧集、角色和人物，以及剧集反查所属条目的关系 |
| `subject-relations.jsonlines` | 条目前传与续集等关系 |
| `subject-characters.jsonlines`、`person-characters.jsonlines` | 条目内角色排序和按条目匹配配音者 |
| `subject-persons.jsonlines` | 条目与制作人员的关系 |

测试将内嵌样本动态打包，用实际的 `GenerateIndex` 和 `Move` 写入临时目录，再通过新的 `ArchiveData` 实例读取结果。测试可在离线环境重建索引。修改数据时需保留用例对关联关系、排序和字节偏移的预期。 [档案回归测试](../../ArchiveRelationsTests.cs) · [档案实现](../../../Jellyfin.Plugin.Bangumi/Archive/ArchiveData.cs)

从仓库根目录可用以下命令运行档案测试。

```sh
dotnet test Jellyfin.Plugin.Bangumi.Test --filter FullyQualifiedName~ArchiveRelationsTests
```

完整测试步骤见[运行自动化测试](../../../docs/本地调试环境.md#运行自动化测试)。

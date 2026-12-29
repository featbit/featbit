# 项目级 Flag 定义与环境配置

> 设计草案 · 2026-12-17
>
> 新版本部署后，所有项目只允许新建项目级 Flag。已有环境级 Flag（Legacy）保留原有身份、行为和编辑能力，升级时不自动合并。

## 1. 数据所有权与写入范围

项目级 Flag 在数据库中只保存一份定义。环境只保存自己设置的开关和 targeting。评估端读取时组合两者。项目有多少个环境，都不改变一次定义编辑需要写入的业务记录数。

| 操作 | 定义写入 | 环境配置写入 |
| --- | --- | --- |
| 创建 Flag，省略 IsEnabled 或传 false | 插入一条定义 | 无 |
| 创建 Flag，IsEnabled 为 true | 插入一条定义 | 定义提交后仅为请求环境插入一条开启配置 |
| 修改名称、描述、Tags、variation 值 | 更新一条定义 | 无 |
| 归档、恢复归档 | 更新一条定义 | 无，保留已有配置 |
| 物理删除已归档的 Flag | 删除一条定义 | 按 DefinitionId 清理关联配置 |
| 创建环境 | 无 | 无，使用 Defaults。启用 Redis 时按第 5.6 节初始化新环境缓存 |
| 第一次修改 Test 开关或规则 | 无 | 插入 Test 的配置 |
| 后续修改 Test targeting | 无 | 仅更新 Test 的配置 |
| 从 Test 复制设置到 Production | 无 | 仅写入 Production 的配置 |

例如，项目有 Test 和 Production 两个环境。以默认关闭状态新建 `checkout` 后，两个环境都能读取该 Flag，配置表中还没有记录。在 Test 打开后，配置表中只有 Test 一行。项目将某个 variation 的值从 `blue` 改为 `green`，只更新项目定义。各环境仍按原规则选择 variation，选中该 ID 时得到新值。

本功能不使用显式数据库事务或多文档事务。业务操作依赖单条记录条件写入和唯一索引。定义保存无需逐环境写库、等待各环境确认或执行跨环境补偿。缓存刷新和 SDK 通知属于运行时分发，详见第 5 节。

## 2. 数据结构

建议新增两个独立的表或集合，保留现有 `feature_flags` / `FeatureFlags` 专门存储 Legacy。这样无需放宽现有定义字段的非空约束，也不会让旧读取器把仅含配置的记录当作完整 Flag。

```mermaid
erDiagram
    PROJECT ||--o{ FLAG_DEFINITION : owns
    PROJECT ||--o{ ENVIRONMENT : owns
    FLAG_DEFINITION ||--o{ FLAG_CONFIGURATION : configures
    ENVIRONMENT ||--o{ FLAG_CONFIGURATION : contains
    ENVIRONMENT ||--o{ LEGACY_FLAG : retains
```

### 2.1 FlagDefinitions

```text
FlagDefinition {
    Id, ProjectId
    Key, NormalizedKey
    Name, Description, Tags
    VariationType
    Variations: [{ Id, Name, Value }]
    Defaults: { EnabledVariationId, DisabledVariationId, InsightsEnabled }
    IsArchived
    Revision
    CommittedVersion: long
    Pending?: { Version: long, Value: FlagDefinitionValue }
    CreatedAt, CreatorId, UpdatedAt, UpdatorId
}
```

- 创建时由服务端对通过 ASCII 格式校验的 Key 执行 `ToLowerInvariant()` 生成 NormalizedKey。项目内查重和按 Key 定位定义共用唯一索引 `(ProjectId, NormalizedKey)`，无需另建 `(ProjectId, Key)` 索引。保留 Key 原始大小写用于返回、权限匹配、SDK 下发及分桶。Key、VariationType 和已有 variation 的 Id 固定。
- 建立 `(ProjectId, UpdatedAt)` 索引用于增量同步，建立 `(ProjectId, IsArchived, CreatedAt)` 索引用于归档筛选和默认列表排序。
- Defaults 在创建时确定，首版保持不变。未配置环境默认关闭，无目标用户或规则，开启时默认规则将全部流量分配给 EnabledVariationId，关闭时返回 DisabledVariationId。两个 ID 必须属于该定义。
- 默认值只在没有配置时使用。首次保存将完整的环境配置写入目标环境，后续无需逐字段继承。若未来允许修改 Defaults，需明确这会影响所有尚未配置的环境。
- 归档期间保留 Key 唯一约束。物理删除后释放 Key，重新创建时仍执行第 3.1 节的查重，并生成全新的 DefinitionId。

### 2.2 FlagConfigurations

```text
FlagConfiguration {
    Id, DefinitionId, EnvId
    IsEnabled, DisabledVariationId
    TargetUsers, Rules, Fallthrough
    InsightsEnabled
    Revision
    CommittedVersion: long
    Pending?: { Version: long, Value: FlagConfigurationValue }
    CreatedAt, CreatorId, UpdatedAt, UpdatorId
}
```

- 唯一索引 `(DefinitionId, EnvId)`，另建 `(EnvId, UpdatedAt)` 索引。服务端校验定义和环境属于同一项目，并验证所有 variation 和 Segment 引用。
- 不存 Key、Name、Description、Tags、VariationType、Variations 或归档状态。规则和流量分配只引用 variation Id。配置中不保存完整 Flag 副本或项目定义的应用进度。
- 使用独立 Revision 做条件更新。定义和配置各自的 Pending 与 CommittedVersion 见第 5.5 节。现有 Legacy 的 Pending 和 CommittedVersion 保持原语义。

### 2.3 Flag 身份与环境配置

项目级 Flag 在所有环境中直接使用 `FlagDefinition.Id` 作为对外 FlagId。Legacy 继续使用 `FeatureFlag.Id`。读取模型中的 `Id` 即 FlagId。环境中的有效 Flag 由 `(EnvId, FlagId)` 唯一定位，首次保存配置不会改变 FlagId。

管理端列表和详情按下表返回。示例中项目定义 F001 仅在 Test 保存了配置，两个环境共享定义版本 R2。

| Scope | EnvId | Id | Revision | ConfigurationId | ConfigurationRevision |
| --- | --- | --- | --- | --- | --- |
| Environment | Test | L001 | R1 | null | null |
| Project | Test | F001 | R2 | C001 | R3 |
| Project | Production | F001 | R2 | null | null |

`Revision` 表示 Legacy 记录或项目定义的版本。对项目级 Flag，`ConfigurationRevision` 表示当前环境已提交的配置版本，未配置时为 null。可据此判断是否使用默认配置。Legacy 的环境字段仍保存在原记录中。

`FlagConfiguration.Id` 是配置记录独立的非空主键。管理端以只读字段 `ConfigurationId` 返回它，便于排查问题时关联审计和存储记录。没有已提交的独立配置时返回 null。客户端保存时无需回传该字段，服务端也不依赖它选择写入目标。

[实验绑定](../../../modules/back-end/src/Infrastructure/Services/ExperimentFlagBinding.cs)、环境草稿、审批、定时任务和 Trigger 使用 EnvId 与 FlagId 引用有效 Flag。已有 Legacy 引用保持不变。按 Id 读取时，在授权环境内查找 Legacy 或所属项目的定义，再按需加载当前环境配置。只有 FlagId 且缺少环境上下文的入口必须补充 EnvId 才能读取项目级 Flag 的环境状态。

### 2.4 Trigger 的环境绑定

在 [Trigger](../../../modules/back-end/src/Domain/Triggers/Trigger.cs) 增加可空的 `EnvId`，保留现有 TargetId、Trigger Id 和 Token。Flag Trigger 的 TargetId 始终使用对外 FlagId。即使当前环境尚无配置，也能创建 Trigger，无需预建配置或保存 ConfigurationId。

| 绑定对象 | TargetId | EnvId |
| --- | --- | --- |
| 升级前已有的 Legacy Flag | 原 FeatureFlag.Id | null 或字段缺失，仅从原 Legacy 记录解析环境 |
| 升级后新建 Trigger 绑定 Legacy Flag | 原 FeatureFlag.Id | 原记录所属环境 |
| 项目级 Flag | FlagDefinition.Id | 创建 Trigger 时指定的环境，必填 |

#### 管理入口

沿用 [TriggerController](../../../modules/back-end/src/Api/Controllers/TriggerController.cs) 的 `/api/v{version}/triggers` 路由。服务端先解析目标环境及 Flag 归属，再按该环境校验组织边界和现有管理权限。

- **创建。** POST 请求体增加 envId。项目级 Flag 必须提供 envId，并验证该环境属于定义所在项目。旧客户端仅传 targetId 时只允许匹配 Legacy，由服务端补齐并保存 EnvId。传入的环境与 Legacy 所属环境不符时拒绝创建。
- **列表。** GET 查询参数增加 envId。按 `(EnvId, TargetId)` 过滤。查询 Legacy 时，在确认原记录归属后，同时返回该 TargetId 下 EnvId 为空的旧 Trigger。省略 envId 仅支持 Legacy，不能返回项目级 Flag 在所有环境的 Trigger。
- **编辑、重置 Token 和删除。** 通过 Trigger Id 读取已保存的绑定，再检查目标环境权限。旧记录按上表解析。禁止通过编辑更换 EnvId 或 TargetId。客户端切换环境不会改变已签发 Token 的作用范围。

#### Token 执行

保留 [RunTrigger](../../../modules/back-end/src/Application/Triggers/RunTrigger.cs) 的 `POST /api/v{version}/triggers/run/{token}` 及现有 Token 校验。执行时只使用已保存的绑定，不接受调用方指定目标环境。旧记录缺少 EnvId 时仅查 Legacy 原 Id，禁止按 Key 查找替代对象。目标已删除、归属不符或无法解析时停止执行，不能影响同 Key 重建的 Flag。

Legacy 沿用原开关逻辑。项目级 Flag 按 `(EnvId, TargetId)` 读取当前有效状态，已达到目标状态时直接成功，不创建配置。需要变更时使用本次读取的 ConfigurationRevision，按第 4.2 节仅写目标环境配置。首次开启从 Defaults 构造配置，配置冲突时不能覆盖并发修改。审计和通知均使用绑定的环境，其他环境及共享定义保持不变。

### 2.5 审批、草稿和定时任务的环境隔离

[FlagChangeRequest](../../../modules/back-end/src/Domain/FlagChangeRequests/FlagChangeRequest.cs)、[FlagDraft](../../../modules/back-end/src/Domain/FlagDrafts/FlagDraft.cs) 和 [FlagSchedule](../../../modules/back-end/src/Domain/FlagSchedules/FlagSchedule.cs) 已有 EnvId 和 FlagId。统一用 `(EnvId, FlagId)` 定位目标环境中的 Flag，沿用各记录自己的 Id 区分同一目标的多条申请、草稿和任务。无需新增 DefinitionId、修改旧引用或回填 Legacy 数据。

#### 创建、查询与关联

- **创建。** 从已授权的请求环境解析有效 Flag。草稿及其关联的审批、定时任务使用同一对 EnvId 和 FlagId。项目级 Flag 使用 DefinitionId 作为 FlagId，即使尚无配置也可创建草稿，无需提前插入配置。
- **待处理变更。** [GetPendingChanges](../../../modules/back-end/src/Application/FeatureFlags/GetPendingChanges.cs) 在查询审批和定时任务时同时限定当前 EnvId、FlagId 和原有状态条件。按 FlagDraftId 加载草稿时核对其 EnvId 和 FlagId 与来源记录一致。
- **审批列表。** [GetChangeRequestList](../../../modules/back-end/src/Application/ChangeRequests/GetChangeRequestList.cs) 先按授权范围筛选和分页。若结果包含多个环境，按 EnvId 分组批量读取各组的 Flag，用 `(EnvId, FlagId)` 匹配每条审批及对应的环境配置。不能仅按 FlagId 去重或取首条匹配结果。
- **审批和任务管理。** 查看、批准、拒绝、应用或取消时，先校验记录所属组织和请求环境。通过 FlagDraftId、ScheduleId 等关联其他记录时，在变更任何状态前核对 EnvId、FlagId 和草稿关联。即使操作者同时拥有两个环境的权限，也不能把不同环境的记录关联起来。

#### 应用草稿与定时执行

[手动应用审批](../../../modules/back-end/src/Application/FeatureFlags/ApplyFlagChangeRequest.cs) 和 [定时任务执行器](../../../modules/back-end/src/Infrastructure/AppService/FlagScheduleWorker.cs) 从审批或任务记录取得 EnvId、FlagId 和 FlagDraftId，一并交给 [ApplyDraftAsync](../../../modules/back-end/src/Infrastructure/AppService/FeatureFlagAppService.cs)。后台可跨环境扫描到期任务，但每次执行和重试都必须使用该任务保存的环境。

1. 按三个字段核对草稿，再按 `(EnvId, FlagId)` 读取当前有效 Flag。关联不一致或原目标已删除时停止执行，不能按 Key 改绑同名新 Flag，也不能将变更标为已应用。
2. 重新校验权限、目标状态和引用。Legacy 沿用原有草稿冲突检查。项目级 Flag 的环境草稿保存创建时所依据的 ConfigurationRevision，首次配置为 null。执行时按第 4.2 节检查该版本，不能用执行时新读到的版本替换草稿的预期版本。
3. 项目级 Flag 只应用目标环境的配置变更，不将完整组合对象保存到旧仓储，也不覆盖共享定义。冲突时不覆盖现有配置，不标记为已应用。审计和通知均以任务或审批绑定的环境为准。

## 3. 唯一性与兼容策略

### 3.1 创建项目级 Flag

沿用 [FeatureFlagController.CreateAsync](../../../modules/back-end/src/Api/Controllers/FeatureFlagController.cs#L124) 的 `POST /api/v{version}/envs/{envId}/feature-flags` 和 [CreateFeatureFlagPayload](../../../modules/back-end/src/Application/FeatureFlags/CreateFeatureFlag.cs)。不新增项目级 API。EnvId 提供操作上下文，服务端解析所属 ProjectId。新建 Flag 的 Scope 固定为 Project。项目至少要有一个可访问的环境才能通过该接口创建 Flag。

1. 在写入前校验环境访问权限、项目创建权限、Key、variations 和默认值。若 IsEnabled 为 true，还需按待创建的 Key、Tags 和当前环境检查开关权限及适用的审批要求。任一检查未通过时不创建定义。
2. 从主库查询该项目所有环境内是否有同 Key 的 Legacy Flag，包含已归档记录。通过环境和项目关系限定范围，沿用不区分大小写的查重语义。冲突时只展示用户有权查看的详情。
3. 未发现冲突时直接插入项目定义。并发创建由项目唯一索引裁决，重复 Key 返回冲突。无需额外登记表、项目锁或项目计数器。
4. Name、Key、Description、Tags、VariationType 和 Variations 写入定义。EnabledVariationId、DisabledVariationId 和 InsightsEnabled 写入定义的 Defaults。IsEnabled 仅表示请求环境的初始开关状态。省略或为 false 时无需创建配置。为 true 时，定义提交后以 Defaults 构造当前环境的完整配置并开启，按第 4.2 节首次插入。其他环境保持默认关闭。
5. 创建完成后返回请求环境的完整 Flag，身份及版本字段见第 2.3 节。定义创建和环境开启分别审计。两次写入独立，期间当前环境可能短暂读到默认关闭状态。

若定义已提交但开启失败，保留定义并在响应中明确返回 FlagId、目标环境及开启失败原因。调用方重新读取该环境的状态，仍需开启时使用已有 toggle 接口及最新 ConfigurationRevision，不能重复创建或覆盖并发保存的配置。使用 GatedCommit 时按第 5.5 节先提交定义，再提交配置。请求等待超时时返回已受理的阶段和 FlagId，不能将 Pending 报告为已生效。若定义仍待提交且开启尚未发起，明确提示调用方在定义生效后通过 toggle 完成开启。

这个检查成立的前提是部署后项目内的 Legacy Key 集合不能扩大。Legacy 编辑和恢复归档只能修改原环境中仍存在的记录，禁止修改 Key、变更 EnvId 或移动项目归属。更新未命中时不得通过 upsert、重试或历史恢复重新创建记录。各编辑入口保留现有并发控制，详见第 4 节。

### 3.2 环境级 API 与数据归属

保留现有环境级 Flag 路由。服务端按第 5.1 节解析已有 Flag 的实际 Scope，再根据操作和字段归属选择权限、版本检查及写入目标。客户端不能通过传入 Scope 或 ProjectId 改变目标。

| 现有操作 | Scope = Environment（Legacy） | Scope = Project |
| --- | --- | --- |
| 创建、克隆 | 禁止新增 Legacy | 创建项目定义，初始开关按第 3.1 节处理 |
| 列表、按 Key 或 Id 读取 | 当前环境原记录 | 定义与当前环境配置或 Defaults 的组合 |
| name、description、general、tags、variations | 更新原记录 | 更新共享定义，对整个项目生效 |
| toggle、targeting、off-variation、insight-collection | 更新原记录 | 仅写当前环境配置 |
| 通用 PATCH | 沿用原有行为 | 按字段归属更新定义或环境配置，混合两种归属时整体拒绝 |
| archive、restore、delete | 只影响当前环境 | 对整个项目执行下述生命周期操作 |
| 复制到目标环境 | 只可写已有 Legacy | 仅写同一定义下的目标环境配置 |

导入、MCP、后台任务和重试遵守同样的路由和归属规则。管理界面在创建、修改共享字段及生命周期操作前明确展示项目影响范围。旧调用方仍可使用原创建请求，但同一项目不能再逐环境重复创建相同 Key。

项目级 Flag 跨环境复制只写用户指定的目标环境。使用同一定义的 variation Id，禁止沿用 [FlagCopyHelper](../../../modules/back-end/src/Domain/FeatureFlags/FlagCopyHelper.cs) 自动追加缺失 variations 的逻辑。环境专属 Segment 不能直接跨环境引用，共享 Segment 必须覆盖目标环境。

#### Tags 读写兼容

沿用现有环境级路由。服务端按第 5.1 节解析 Flag 的 Scope，详情、列表筛选、权限匹配和 SDK 标签过滤都使用同一来源的 Tags。

| 操作 | Legacy Flag | 项目级 Flag |
| --- | --- | --- |
| 读取 Tags | 读取当前环境的 FeatureFlags.Tags。同 Key 在不同环境可以有不同标签 | 读取所属项目的 FlagDefinitions.Tags，所有环境共享，包括尚未保存配置的环境 |
| `PUT {key}/tags` | 按现有权限替换当前环境的标签 | 校验项目定义编辑权限和定义 Revision，替换整组共享标签 |
| 通用 PATCH 增删标签 | 只修改当前环境的原记录 | 按定义编辑规则增删共享标签，不能在同一请求中修改环境配置 |

沿用 [SetTags](../../../modules/back-end/src/Application/FeatureFlags/SetTags.cs) 的替换语义，传入空数组清空该 Flag 的标签。Legacy 标签原样保留，不迁移、不跨环境合并。项目级标签不写入 FlagConfigurations，也不支持环境覆盖。修改共享标签前，管理端提示影响整个项目。提交后按第 3.3 节和第 5.2 节刷新权限与分发结果。

#### GET all-tags

保留 [GET /api/v{version}/envs/{envId}/feature-flags/all-tags](../../../modules/back-end/src/Api/Controllers/FeatureFlagController.cs#L518) 的字符串数组响应。服务端从已授权的 EnvId 解析 ProjectId，在两路查询中分别应用与环境列表一致的可见性条件。

1. 从 FeatureFlags 选出当前 EnvId 下未归档的 Legacy Flag，提取 Tags。
2. 从 FlagDefinitions 选出当前 ProjectId 下已提交且未归档的项目定义，提取 Tags。无需关联 FlagConfigurations。开关状态不影响标签是否可用。
3. 合并两路标签，按原始字符串区分大小写去重，不套用 Flag Key 的归一化规则。没有可见标签时返回空数组。

[PostgreSQL](../../../modules/back-end/src/Infrastructure/Services/EntityFrameworkCore/FeatureFlagService.cs#L77) 可分别投影两路 Tags 数组，在服务端展开后统一去重。[MongoDB](../../../modules/back-end/src/Infrastructure/Services/MongoDb/FeatureFlagService.cs#L99) 可分别对两个集合执行带过滤条件的 `DistinctAsync`，再对两组结果求并集。两端都无需加载完整 Flag 或逐个环境查询。

例如 Legacy Flag `checkout` 在 Test 的标签为 `testing`、`team-a`，在 Production 为 `critical`。项目级 Flag `payment` 的标签为 `payment`、`team-a`。假设两者均可见且未归档，Test 的 all-tags 返回 `testing`、`team-a`、`payment`，Production 返回 `critical`、`payment`、`team-a`。归档 payment 后，Test 仍保留 checkout 使用的 `team-a`。

#### 归档、恢复和物理删除

沿用[现有删除入口](../../../modules/back-end/src/Application/FeatureFlags/DeleteFeatureFlag.cs)的生命周期规则。Legacy 仍在原环境操作。项目级 Flag 的生命周期由项目定义统一控制。

1. **归档。** 将 IsArchived 设为 true。归档生效后，所有环境停止评估该 Flag，SDK 按归档事件移除有效项。保留定义和全部配置，允许从归档列表查看和恢复。
2. **恢复归档。** 将 IsArchived 设为 false。沿用原 DefinitionId 和各环境配置，未配置环境继续使用 Defaults。归档和恢复均按定义编辑流程发布。
3. **物理删除。** 仅允许删除已提交归档且没有待发布定义变更的记录。以 ProjectId、DefinitionId、预期 Revision、IsArchived 为 true 和 Pending 为空作为单次删除条件。并发恢复或版本变化导致未命中时，停止删除，不清理配置。删除成功后不可恢复，后续操作和延迟重试始终绑定原 DefinitionId，不能按 Key 重新定位同名新定义。

物理删除是清理多个环境关联记录的特例，不需要逐环境执行配置编辑或发送配置变更。历史记录不参与级联删除。

- PostgreSQL 在 FlagConfigurations.DefinitionId 上建立指向 FlagDefinitions.Id 的外键并使用 `ON DELETE CASCADE`。删除定义时由数据库清理关联配置，无需显式事务。
- MongoDB 先条件删除定义，再按原 DefinitionId 执行 `DeleteMany`。定义删除后即不可见。清理失败时记录原 DefinitionId 并按该 Id 重试。并发写入可能晚于清理，配置写入后若确认定义已删除，也按原 Id 清理残留。读取、Segment 反查、增量同步和发布协调器均排除已确认缺失定义的孤立配置，查询失败不能作为清理依据。

### 3.3 权限与审批

#### 操作与授权范围

| 操作 | 授权范围 | 权限目标 |
| --- | --- | --- |
| 创建项目级 Flag | 项目 | 请求环境所属项目，创建时开启还需当前环境的 Toggle 权限 |
| 修改名称、描述、Tags、variations，归档、恢复或删除定义 | 项目 | 所属项目下的 Flag 定义 |
| 查看环境内的 Flag、修改开关、targeting 或 InsightsEnabled | 环境 | 当前环境下的 Flag，分别检查对应操作权限 |
| 复制配置 | 来源和目标环境 | 来源 Flag 的读取权限及目标 Flag 对应的修改权限 |
| 查看或编辑 Legacy | 环境 | 沿用原有资源和操作权限 |

项目定义权限与环境配置权限独立授予。仅有 Test 编辑权限不能修改共享返回值，项目定义编辑权限也不自动授予 Production 开关权限。通用 PATCH 先校验全部字段的归属和权限，混入越权字段时整次拒绝。涉及受保护环境的共享变更在定义写入前完成适用审批。

#### 权限目标解析

现有 [PostgreSQL](../../../modules/back-end/src/Infrastructure/Services/EntityFrameworkCore/PermissionTargetResolver.cs) 和 [MongoDB](../../../modules/back-end/src/Infrastructure/Services/MongoDb/PermissionTargetResolver.cs) 的 ResolveFlagAsync 都直接关联 FeatureFlags。两端都需扩展解析逻辑，供[环境权限检查](../../../modules/back-end/src/Application/FeatureFlags/FlagPermissionGuard.cs)及其他入口共用。

1. 服务端从 EnvId 解析环境、项目及所属组织，校验当前工作区和组织边界。使用第 5.1 节的来源判定规则，在当前环境查 Legacy，在所属项目查定义。两路都命中时报告冲突，缺失或归属不符时拒绝操作。
2. Legacy 使用原记录的 Key 和 Tags。项目级 Flag 按 NormalizedKey 定位已提交的 FlagDefinition，使用定义中保存的 Key 和 Tags 构造权限目标，避免请求大小写影响权限判断。两者都使用 `RN.ForFlag(projectKey, envKey, flagKey, flagTags)` 匹配现有环境策略。此步骤无需查询或创建 FlagConfigurations，首次保存之前即可授权。
3. 共享字段和生命周期操作使用从 EnvId 解析出的 ProjectId 校验项目操作权限。现有路由的授权检查需按 Scope 分派，环境编辑权限不能替代项目权限，也不能要求已有项目权限的用户额外具备环境编辑权限。创建时开启按第 3.1 节另行检查。不得由客户端提供的 Scope 或 ConfigurationId 决定授权范围。

Tags 参与权限匹配。修改前按已保存的资源检查权限，提交后使依赖旧 Tags 的权限缓存失效。各环境下次访问按新 Tags 重新判定，覆盖尚未保存配置的环境。列表、详情和按 Id 查询使用一致的可见性规则，筛选和计数不得暴露无权查看的资源。

环境审批、草稿和定时任务按第 2.5 节绑定并校验目标。其他自动任务也要在执行时重验权限和引用，并按第 4 节执行对应入口的并发检查。历史查询和恢复的权限见第 3.4 节。

### 3.4 AuditLog 与 FlagRevision

[现有变更处理](../../../modules/back-end/src/Application/FeatureFlags/OnFeatureFlagChanged.cs)分别写入审计日志和版本快照。AuditLog 用于回答谁在何时修改了哪些内容，FlagRevision 保存可供比较和恢复的历史版本。两者沿用现有存储，按实际修改的作用域记录。一次项目定义修改只产生一条项目审计和一份定义快照，无需为各环境复制历史。

#### AuditLog 的存储与写入

在 [AuditLog](../../../modules/back-end/src/Domain/AuditLogs/AuditLog.cs) 增加可空的 `ProjectId`，沿用可空的 `EnvId`。在 [AuditLogRefTypes](../../../modules/back-end/src/Domain/AuditLogs/AuditLogRefTypes.cs) 增加 `FlagDefinition` 和 `FlagConfiguration`，同步更新类型校验、查询过滤及展示。三类 Flag 的 `RefId` 均存对外 FlagId 的字符串形式。WorkspaceId、OrganizationId、操作人、操作类型、时间和备注沿用现有规则。

| 操作 | ProjectId | EnvId | RefType | RefId | DataChange 的内容 |
| --- | --- | --- | --- | --- | --- |
| 编辑 Legacy L001 | null | Test | FeatureFlag | L001 | 原完整 Flag |
| 创建、编辑、归档、恢复或物理删除 F001 | P001 | null | FlagDefinition | F001 | 项目定义 |
| 首次保存或修改 Test 配置 | P001 | Test | FlagConfiguration | F001 | Test 配置，含配置主键 C001 |
| 修改 Production 开关 | P001 | Production | FlagConfiguration | F001 | Production 配置，含该环境自己的配置主键 |

`DataChange.Previous` 和 `Current` 仅序列化对应作用域的变更前后数据。首次保存配置时 Previous 为空，Current 中的配置 Id 即 ConfigurationId，无需为它增加审计列。展示首次变更时可用第 2.1 节的 Defaults 解释此前生效的值。未配置环境的读取、缓存重建和定义事件分发不产生配置审计或配置快照。

物理删除成功后，按原 FlagId 记录一次删除审计，Previous 保存删除前的归档定义，Current 为空。保留已有 AuditLog 和 FlagRevision，删除不生成空快照。历史快照不能重建已删除的 Flag，也不能应用到同 Key 的新 Flag。

#### 历史查询与分页

先按工作区、组织和权限限定可见范围，再由服务端从已授权环境解析 ProjectId。单个 Flag 的历史用 `RefId = FlagId` 限定。项目级 Flag 在环境详情中展示以下两个条件的并集，每条记录标明项目或具体环境。

- 定义历史满足 `RefType = FlagDefinition`、当前 ProjectId 和 `EnvId IS NULL`，并要求具备该定义的历史查看权限。
- 配置历史满足 `RefType = FlagConfiguration`、当前 ProjectId 和当前 EnvId，并要求具备该环境的历史查看权限。

例如先创建 F001，再开启 Test、修改共享 variation、修改 Production 规则。拥有相应权限的 Test 用户能看到前三次操作，看不到 Production 的规则及其变更内容。项目定义详情只查定义历史。Legacy 仍按 `FeatureFlag + EnvId + RefId` 查询，旧日志不要求存在 ProjectId。

在同一审计表或集合内用 OR 合并可见条件，统一应用时间、操作人和操作类型等过滤，按 `CreatedAt DESC, Id DESC` 排序后分页。总数使用相同条件。环境审计列表和 Flag 最近修改人、时间及备注查询也要覆盖两种新类型，保留各入口原有的操作过滤规则。跨环境查询逐环境检查权限，不能仅凭 RefId 或空 EnvId 放宽范围。日志详情、快照和历史比较沿用相同授权规则。

#### FlagRevision 的快照与恢复

保留 [FlagRevision](../../../modules/back-end/src/Domain/FlagRevisions/FlagRevision.cs) 的 Id、Flag 和 Comment。新增可空的 `AuditLogId`、`Definition` 和 `Configuration`。新模型的快照通过 AuditLogId 关联对应审计，复用其作用域、时间及操作人。PostgreSQL 的两个新快照字段使用 JSONB，MongoDB 使用嵌入文档。每份快照仅填充下表中一个载荷字段。

| 来源 | 快照字段 | 恢复范围 |
| --- | --- | --- |
| Legacy | Flag | 保留完整 FeatureFlag 和旧读取路径，限原环境已有记录 |
| 项目定义 | Definition | 仅恢复允许修改的共享字段，走项目编辑和审批流程 |
| 环境配置 | Configuration | 仅恢复原环境的开关、targeting 和 InsightsEnabled |

快照保存本次已提交的状态，排除 Pending 等发布内部数据。首次配置保存前没有配置快照。读取旧版本时支持仅含 Flag 的历史记录，无需关联新日志。查询新版本时先校验审计范围，再按 AuditLogId 批量加载所需快照。审计时间线直接读取 AuditLog，缺少快照时仍显示日志并标记该版本不可恢复。

恢复是一笔新的编辑。服务端校验快照归属和当前权限，按第 4 节对应入口的并发规则写入，成功后生成新的 Revision、审计和快照。保留现有主键、归属和创建信息，不复制历史版本号。恢复定义时遵守 Key、VariationType、Defaults 和 variation Id 的约束，不能移除后来新增的 variation。恢复环境配置时对照当前定义和目标环境重新验证 variation、Segment 及实验限制。无法满足约束时拒绝恢复。归档、恢复归档和删除走生命周期接口，不能用快照重新创建已删除的 Legacy Flag。

业务记录、审计和快照沿用独立写入，不引入事务。新模型对同一次已提交变更复用稳定的审计 Id，快照按非空 AuditLogId 唯一约束防止重复。部分写入失败时记录变更标识和失败步骤，重试只补写缺失的历史记录，使用原变更载荷，避免用最新业务状态替代历史版本。未能写入审计时需报告历史缺口，不能承诺业务写入和历史记录原子完成。

## 4. 并发与引用完整性

### 4.1 Legacy Flag

各入口保留现有请求参数、版本检查和存储层并发机制。例如，[修改 targeting](../../../modules/back-end/src/Application/FeatureFlags/UpdateTargeting.cs) 继续校验客户端提交的 `Revision`，版本不匹配时返回冲突。[切换开关](../../../modules/back-end/src/Application/FeatureFlags/ToggleFeatureFlag.cs) 继续允许客户端只提交目标状态，无需补传 `Revision`。所有 Legacy 入口均无需 `ConfigurationRevision`，写入范围遵守第 3.1 节。

### 4.2 项目级 Flag

项目定义和环境配置独立做乐观并发控制。修改定义时以 Id 和预期 `Revision` 做条件更新。编辑项目级 Flag 的环境配置时，客户端只提交目标环境读取时的 `ConfigurationRevision` 作为并发版本，对应存储中的 `FlagConfiguration.Revision`。无需提交定义版本，也不计算组合版本。

开关、targeting、InsightsEnabled、复制到目标环境和恢复环境配置均遵循同一规则。服务端根据 EnvId 和 Flag Key 解析所属项目的定义，以 `(DefinitionId, EnvId)` 定位目标配置。复制和恢复使用目标配置的当前预期版本，不能使用来源环境或历史快照中的版本。

- 显式提交 null 表示预期尚无配置。需要保存时只允许插入，由服务端生成配置 Id 和初始 Revision。若已有配置或并发插入触发唯一索引冲突，返回冲突并要求重新加载。缺少版本字段的处理见第 4.4 节。
- 提交非空版本时，以 DefinitionId、EnvId 和预期配置版本为条件更新，保留配置 Id 并生成新 Revision。未命中时返回冲突，不转为插入。MongoDB 的[通用替换方法](../../../modules/back-end/src/Infrastructure/Services/MongoDb/MongoDbService.cs#L66)只按 Id 匹配，不能直接承担该检查。

保存前，服务端读取当前已提交的定义，重新检查权限、生命周期状态、variation 和 Segment 引用。定义版本变化本身不构成配置冲突。例如用户编辑 Test 的规则期间，另一人修改了定义描述，只要 Test 的配置版本仍匹配且校验通过，就可以保存。第 5.3 节用于缓存校验的版本对和第 5.5 节的发布版本均不作为客户端编辑条件。

定义与配置是两条独立记录，保存前的校验无法排除后续并发定义变更。首版采用以下约束。

- variation Id 永不复用。允许新增和修改名称、值。首版不物理删除已有 variation，避免并发 targeting 保存后出现悬空引用。需要下线时先停止新增引用，保留原 ID 的解析能力。
- 修改 value 会影响所有选中该 ID 的环境。Tags 也会改变[按标签过滤的评估结果](../../../modules/evaluation-server/src/Api/Services/FeatureFlagService.cs#L42)。保存前展示影响，实验检查范围见第 4.3 节。
- 归档或删除以定义状态为准。与之并发的配置保存不能使 Flag 重新可见。残留配置按第 3.2 节处理。跨项目引用或无效 variation 应报告数据异常，不将其解释为 Legacy 或默认配置。

### 4.3 实验保护

实验仍通过 `(EnvId, FlagId)` 绑定环境中的有效 Flag。项目级 Flag 的 FlagId 为 DefinitionId。沿用 [PostgreSQL](../../../modules/back-end/src/Infrastructure/Services/EntityFrameworkCore/FeatureFlagService.cs#L114) 和 [MongoDB](../../../modules/back-end/src/Infrastructure/Services/MongoDb/FeatureFlagService.cs#L129) 的判定规则。一次检查使用同一个 UTC 当前时间，实验只要存在一条满足 `ObservationEnd == null || ObservationEnd > now` 的 ExperimentRun，就仍在观察期内。按实验 Id 去重。没有运行记录或所有观察窗口均已结束的实验不计入。

| 操作 | 检查范围 | 处理方式 |
| --- | --- | --- |
| 修改已有 variation 的值、归档或物理删除项目定义 | 所属项目全部环境中绑定该 DefinitionId 的实验 | 展示潜在影响，沿用现有操作限制，不因存在运行实验额外拒绝操作 |
| 关闭 InsightsEnabled | 目标环境中绑定该 FlagId 的实验 | 仍有观察期未结束的实验时，服务端拒绝关闭 |
| 修改名称、描述、开关或 targeting | 沿用现有入口规则 | 不新增项目范围的实验检查 |
| 编辑 Legacy | 原环境和原 FlagId | 保留现有行为，其他环境同 Key 的 Flag 不参与 |

项目范围检查由服务端根据定义所属 ProjectId 确定环境集合，批量查询 `Experiment.EnvId` 属于该集合且 `Experiment.FlagId == DefinitionId` 的实验，再按上述条件查询运行记录。不能仅从 FlagConfigurations 枚举环境，使用 Defaults 的环境也可能绑定实验。按环境展示可查看的实验，其他受影响环境仅给出不含名称和 Id 的提示。检查只读，不修改实验或环境配置。

环境级的 [running-experiments 查询](../../../modules/back-end/src/Application/FeatureFlags/GetRunningExperiments.cs) 保持原范围。[关闭 Insights 的校验](../../../modules/back-end/src/Application/FeatureFlags/UpdateInsightCollection.cs#L56) 只在目标环境的有效值从 true 变为 false 时触发，命中时返回 `BusinessRuleViolation`。首次保存按 Defaults 确定旧值，复制配置和历史恢复按目标环境的旧值判断。项目级配置写入由服务端执行同一检查，不能仅依赖页面提示。开启或保持原值不触发该限制。

例如 Production 的实验仍在观察期，Test 没有运行实验。修改共享 variation 值时应提示 Production 的实验可能受影响。此时 Production 不能关闭 Insights，Test 可以关闭。共享变更只触发影响提示，是否允许提交仍由权限、审批和生命周期规则决定。

### 4.4 API 的 Revision 请求和返回契约

沿用 [FeatureFlagController](../../../modules/back-end/src/Api/Controllers/FeatureFlagController.cs) 和 [ChangeRequestController](../../../modules/back-end/src/Api/Controllers/ChangeRequestController.cs) 的路由。下表使用 JSON 字段名和现有 ApiResponse 的数据类型。服务端先按第 3.2 节确定实际 Scope，再校验对应的版本参数。不能因请求缺少新字段而改走 Legacy 写入逻辑。

#### 读取和创建

详情、按 Id 读取、[列表项](../../../modules/back-end/src/Application/FeatureFlags/FeatureFlagVm.cs)和创建完成后的 Flag 均按第 2.3 节返回版本。客户端根据 scope 和本次编辑的字段选择版本。已有 Legacy 接口无需调用方新增请求参数。

| 读取结果 | revision | configurationRevision |
| --- | --- | --- |
| Legacy | 原 FeatureFlag.Revision | null |
| 项目级，当前环境未配置 | 定义 Revision | 显式 null |
| 项目级，当前环境已配置 | 定义 Revision | 当前环境配置的 Revision |

创建新 Flag 无需提交预期版本。创建时开启当前环境的首次配置由服务端按第 3.1 节处理。克隆创建新定义，不沿用来源版本，保留原 bool 返回值。调用方需要版本时重新读取新 Flag。

#### 修改请求

下表中“无”表示该入口沿用当前行为，无需客户端提供版本。除 JSON Patch 和批量复制外，版本放在原请求体中。原先仅接收可选备注的操作也按 Scope 校验，项目级写入不能省略所需版本。

| 操作 | Legacy 请求版本 | 项目级请求版本 | 成功返回 |
| --- | --- | --- | --- |
| name、description、general | 无 | revision | GUID |
| variations | revision | revision | GUID |
| tags、archive、restore、delete | 无 | revision | bool |
| targeting、off-variation | revision | configurationRevision | GUID |
| toggle、insight-collection | 无 | configurationRevision | GUID，未配置且无需写入的情况见下文 |
| 通用 PATCH | 无 | 按字段归属使用下述请求头 | bool |
| copy-settings-to | 无 | 目标环境的 configurationRevision | bool |
| 创建 targeting 审批或定时任务 | revision | configurationRevision | bool，保存预期版本供执行时校验 |

- 项目定义的 `revision` 必须为有效的非空 GUID。项目级环境编辑使用 `configurationRevision`，不得用定义的 `revision` 代替。两个字段不合成一个版本。
- 配置请求必须区分缺少字段、显式 null 和有效 GUID。服务端在反序列化时保留字段是否出现的信息，不能只依赖可空 GUID 的默认值。显式 null 表示预期配置不存在，有效 GUID 表示预期已有该版本。缺少必填字段、空字符串、全零 GUID 或格式错误均按参数错误拒绝，不写入数据。
- [通用 PATCH](../../../modules/back-end/src/Api/Controllers/FeatureFlagController.cs#L318) 保留 JSON Patch 数组。项目定义编辑通过 `X-Flag-Revision` 传 GUID，环境编辑通过 `X-Configuration-Revision` 传 GUID 或字面值 `null`。请求头缺失与传入 `null` 含义不同。一次操作只能修改一个作用域，禁止通过补丁直接改写版本字段。
- 批量复制沿用原结果类型。预检为每个项目级 Flag 返回目标环境的 configurationRevision，执行时逐项携带并校验，不能整批共用一个版本。审批通过、应用和定时执行使用第 2.5 节保存的版本，不能临时换成最新版本。

例如，项目级 Flag 首次开启时，向现有 `PUT {key}/toggle/true` 提交以下请求体。

```json
{ "configurationRevision": null }
```

配置已提交后，再关闭时向 `PUT {key}/toggle/false` 提交上次返回或重新读取的配置版本。

```json
{ "configurationRevision": "3a73e7e1-7ac4-49e4-aaf0-46bf3bb294d9" }
```

#### 响应和冲突

- **GUID 响应。** Legacy 返回原 Flag 版本。项目级定义修改返回已提交的 revision，环境修改返回已提交的 configurationRevision。客户端只更新对应字段，不能用环境修改结果覆盖定义版本。版本匹配且操作无需写入时返回该作用域的当前版本。项目级 Flag 尚未配置且开关或 Insights 已满足请求时，成功响应的数据为 null，不为返回 GUID 而创建配置。
- **bool 响应。** 保持原有成功标识，不在其中编码版本。后续编辑前重新读取目标 Flag。已删除的 Flag 不再有可用版本。
- **尚未提交。** 使用 GatedCommit 时，已提交的操作按上表返回。请求已受理但等待超时时，返回 HTTP 202 和 FlagId、受理阶段，不把 Pending 中的候选 Revision 当作成功提交的版本。客户端重新读取已提交状态后再编辑。
- **冲突。** 预期版本过期、预期不存在但已有配置、预期配置已存在却未命中，或同一记录已有待发布变更时，沿用 [HTTP 409](../../../modules/back-end/src/Api/Middlewares/ApiExceptionMiddlewareExtension.cs#L53)。先校验版本再判断是否无需更新。客户端重新读取并核对变更，不得自动用新版本覆盖他人的编辑。

## 5. 评估、缓存与 SDK 同步

### 5.1 统一读取 Legacy 与项目级 Flag

Backend 和 Evaluation Server 在各自的数据访问层实现相同的读取规则。先根据已授权的 EnvId 解析所属 ProjectId，按调用场景限制可见范围。Backend 沿用完整的 `FeatureFlag` 作为读取模型，评估端沿用等价的 JSON 结构。上层无需自行判断存储来源。

| 数据来源 | 如何得到当前环境的完整 Flag |
| --- | --- |
| Legacy | 直接读取当前 EnvId 下已有的 FeatureFlags 记录，保留原 Id、Key、variations、规则和 Revision |
| 项目定义存在，当前环境已配置 | 取 FlagDefinitions 的共享字段和 FlagConfigurations 的环境字段，按第 2.3 节确定环境身份 |
| 项目定义存在，当前环境未配置 | 按第 2.1 节在内存构造默认配置，返回关闭的 Flag，不插入环境记录 |

组合结果只用于读取。不得把项目级 Flag 的完整读取对象交给旧仓储整条保存。管理端按第 2.3 节返回身份和版本字段。SDK 保持原有字段格式，无需暴露 ConfigurationId。有效更新时间、缓存版本和 SDK 增量游标的关系见第 5.3 节。

#### 按 Key 读取单个 Flag

1. Legacy 沿用现有 `FeatureFlags(EnvId, Key)` 查询语义。项目级分支对请求 Key 执行 `ToLowerInvariant()`，按 `(ProjectId, NormalizedKey)` 直接查询定义。命中后无需再比较原始 Key 的大小写。两路都要检查，避免提前返回掩盖数据冲突。
2. 仅命中 Legacy 时直接返回。仅命中项目定义时，按 `(DefinitionId, EnvId)` 查询配置并组合。其他环境同 Key 的 Legacy 或其他环境的配置不参与本次读取。
3. 两路均未命中时，管理接口返回不存在，SDK 沿用缺失 Flag 的 fallback 行为。两路同时命中时报告数据完整性冲突，不按优先级覆盖。归档和删除按各入口的可见性规则处理。
4. 只有配置查询成功且确认没有记录时才能使用 Defaults。遇到查询失败应返回读取错误。分步读取期间若发现定义版本变化或引用不一致，重新读取并校验，持续异常则报告错误。

#### 环境列表、搜索与分页

按当前 EnvId 读取 Legacy，按所属 ProjectId 读取项目定义。两路都应用权限和可见性条件，沿用单项查询的冲突处理规则。数据库合并两路结果后统一分页，不能分别取第 N 页再拼接。

两路分别执行名称或 Key 搜索、Tags 全部匹配和 IsArchived 筛选。沿用现有列表接口，只需根据 `IsEnabled.HasValue` 判断分页前是否查询环境配置。

| IsEnabled | Legacy | 项目级 Flag |
| --- | --- | --- |
| 未指定 | 不筛选开关 | 分页前不查配置，即使列表要显示开关状态 |
| true | IsEnabled 为 true | 当前环境存在已提交的开启配置 |
| false | IsEnabled 为 false | 当前环境不存在已提交的开启配置，包含已关闭和未配置的 Flag |

开关筛选在计数和分页前完成。项目级分支按 DefinitionId 和当前 EnvId 检查 `CommittedVersion > 0` 且 `IsEnabled = true` 的配置是否存在，无需加载 Rules、TargetUsers 等详情。其他环境的配置和当前环境的 Pending 值不参与判断。

- PostgreSQL 对开启使用 `EXISTS`，对关闭使用 `NOT EXISTS`。用 `UNION ALL` 合并两路投影，外层统一排序和分页。可按相同条件单独执行 `COUNT(*)`。
- MongoDB 在需要筛选时用 `$lookup` 仅投影匹配的开启配置 Id，按结果数组是否为空筛选。用 `$unionWith` 合并两路投影，再用 `$facet` 分别执行 `$count` 和 `$sort → $skip → $limit`。计数分支为空时总数取 0。

合并时只保留 Scope、FlagId 和排序所需字段。`SortBy = "key"` 时按 Key 升序，其余情况按 CreatedAt 降序。Legacy 使用原记录创建时间，项目级 Flag 使用定义创建时间。排序值相同时依次按 Scope 和 FlagId 升序。沿用 [PagedRequest](../../../modules/back-end/src/Application/Bases/Models/PagedRequest.cs) 从 0 开始的 PageIndex，跳过 `PageIndex × PageSize` 条后取 `PageSize` 条。页码越界时返回空列表和实际总数。

分页后按本页 Id 批量加载详情。对本页项目定义，用当前 EnvId 和 `DefinitionId IN (...)` 一次读取已提交配置，确认没有配置时使用 Defaults。空页或仅含 Legacy 时跳过配置加载。按原分页顺序组装结果。每页 20 条时，最多加载 20 份配置详情，开关筛选和计数仍可能检查更多候选记录。

配置查询复用唯一索引 `(DefinitionId, EnvId)`。项目定义的归档筛选和默认排序使用第 2.1 节的列表索引。Legacy 的 `(EnvId, IsArchived, CreatedAt)` 索引可结合执行计划评估。

例如 Test 下有两个 Legacy Flag `flag-a` 和 `flag-b`，项目定义有 `flag-c` 和 `flag-d`。只有 `flag-c` 在 Test 保存了开启配置。按 Key 升序每页两条，第一页返回 a、b，第二页返回 c、d，总数为 4。筛选关闭时必须包含 d，即使它在 Production 已开启。

#### 评估与缓存入口

当前 [PostgresStore](../../../modules/evaluation-server/src/Infrastructure/Store/PostgresStore.cs) 和 [MongoDbStore](../../../modules/evaluation-server/src/Infrastructure/Store/MongoDbStore.cs) 直接读取环境级完整 Flag。按环境、按 Id 回源、评估 API 和 Redis 重建都需要共用上述读取规则。缓存可保存组合结果，不改变数据库中的数据所有权。

项目级 Flag 的环境缓存、暂存版本指针、环境变更消息和去重键都要包含 EnvId 和 FlagId。定义缓存可以按 DefinitionId 共享。对 [IStore](../../../modules/evaluation-server/src/Domain/Shared/IStore.cs) 中只接收 Id 集合的批量读取，调用方需提供环境上下文。例如 Segment 变更后，按订阅环境加载受影响的 Flag，避免同一 Flag 在不同环境间串用配置。

### 5.2 变更传播

现有 Control Plane 的 [ConsistencyMode 默认值](../../../modules/control-plane/src/Api/appsettings.json) 为 `BestEffort`。仅在 `GatedCommit` 模式下，[Flag 处理器](../../../modules/control-plane/src/Api/Application/ControlPlane/FeatureFlagChangeMessageHandler.cs)和 [Segment 处理器](../../../modules/control-plane/src/Api/Application/ControlPlane/SegmentChangeMessageHandler.cs)对非删除变更暂存 Redis 版本并记录 Pending，由[提交协调器](../../../modules/control-plane/src/Api/Application/ControlPlane/CommitCoordinatorWorker.cs)检查在线数据中心的暂存状态后提交并通知评估端。现有删除消息单独清理缓存。第 2.2 节对项目定义和环境配置分别暂存属于本方案拟扩展的能力。

| 事件 | 缓存和通知范围 |
| --- | --- |
| 创建环境 | 仅初始化新 EnvId 的 Flag 缓存和索引，不逐个发布 Flag 创建事件 |
| 项目定义创建、修改、归档、恢复 | 按 ProjectId 和 DefinitionId 失效相关缓存，向项目各环境的订阅者分发变化，包括没有配置的环境 |
| 项目定义物理删除 | 按原 DefinitionId 清理定义缓存、各环境组合缓存、版本指针和索引。归档已负责通知 SDK |
| 环境配置变更 | 仅失效并通知指定 EnvId |
| Segment targeting 变更 | 在 Segment 覆盖的环境中分别反查引用，按第 5.4 节刷新受影响的 Flag |
| Legacy 变更 | 保留现有环境级路径 |

项目端产生一次定义变更事件。分发端按订阅环境组合最新数据，不回写环境配置。缓存以定义和配置的版本组合验证有效性，处理迟到消息时按原 DefinitionId 重新读取当前数据。定义已删除时丢弃旧更新，不得覆盖或移除同 Key 的新 Flag。归档和 Tags 变化还要让原先命中的客户端移除失效项。

数据库写入与消息发送各自可能失败。定义保存成功不代表所有 SDK 已刷新。[现有通知处理](../../../modules/back-end/src/Application/FeatureFlags/OnFeatureFlagChanged.cs)和[可靠性提案](../flag-segment-change-reliability-enhancement/README.md)负责分发层的交付设计。缓存过期、版本核验与重新同步应能从权威数据恢复，无需修复各环境业务记录。

### 5.3 SDK 版本计算与增量同步

#### 有效更新时间

Legacy 沿用原记录的时间、操作人和 Revision。项目级 Flag 只组合已提交的定义 D 和当前环境配置 C。管理端、评估端、缓存重建和实时推送使用相同的计算规则。

| 组合字段 | 当前环境未配置 | 当前环境已配置 |
| --- | --- | --- |
| CreatedAt、CreatorId | D 的创建时间和创建人 | D 的创建时间和创建人 |
| UpdatedAt | D.UpdatedAt | `max(D.UpdatedAt, C.UpdatedAt)` |
| UpdatorId | D.UpdatorId | 取较晚记录的操作人，时间相同时取 D.UpdatorId |
| Revision | D.Revision | D.Revision |
| ConfigurationRevision | null | C.Revision |

例如同一天依次发生以下操作。表中最后两列是读取时计算的值，修改定义不会更新环境配置记录。

| 操作 | 定义时间 | Test 配置时间 | Production 配置时间 | Test 有效时间 | Production 有效时间 |
| --- | --- | --- | --- | --- | --- |
| 创建 Flag | 10:00 | — | — | 10:00 | 10:00 |
| Test 开启 | 10:00 | 10:05 | — | 10:05 | 10:00 |
| 修改共享 variation | 10:10 | 10:05 | — | 10:10 | 10:10 |
| Production 开启 | 10:10 | 10:05 | 10:15 | 10:10 | 10:15 |

缓存按 `(EnvId, FlagId)` 定位，用 `(D.Revision, C.Revision 或 null)` 判断定义和配置是否变化。Revision 用于相等性和并发校验，不按 GUID 大小判断先后。SDK 沿用毫秒时间戳，[ClientSdkPayload](../../../modules/evaluation-server/src/Streaming/Protocol/ClientSdkPayload.cs) 从评估端的 updatedAt 生成 Unix 毫秒值。未引用 Segment 时直接使用上表的有效时间，引用 Segment 时按第 5.4 节计算评估时间。Redis 环境索引使用同一个评估时间作为分数，控制平面的发布版本仍单独管理。

#### 按环境查找增量

`timestamp = 0` 时按第 5.1 节执行全量读取。增量请求先从已授权 EnvId 解析 ProjectId，再分别查询三个来源。下表的时间比较统一使用 UTC Unix 毫秒，与 SDK 游标精度一致。

| 来源 | 候选条件 | 提取的标识 |
| --- | --- | --- |
| FeatureFlags | 当前 EnvId 且 UpdatedAt > timestamp | Legacy FlagId |
| FlagDefinitions | 当前 ProjectId 且 UpdatedAt > timestamp | DefinitionId |
| FlagConfigurations | 当前 EnvId 且 UpdatedAt > timestamp | DefinitionId |

1. 在当前环境内合并后两路的 DefinitionId，并入第 5.4 节中由 Segment 变化反查到的项目级 Flag。定义、配置和 Segment 均有变化时只返回一次。Legacy 按原 FlagId 独立保留，避免把多个 Legacy 合并为一条。
2. 按候选 Id 批量读取最新已提交的定义和当前环境配置，补齐未发生变化的一侧。只有定义变化且当前环境从未保存配置时，也要用 Defaults 组合并返回。仅其他环境的配置变化不触发当前环境更新。
3. 合并 Legacy 和项目级结果。候选查询保留归档及 Tags 变更，避免提前过滤掉客户端需要移除的项。按协议发送移除标记，无法确定旧匹配范围或无法表达移除时，返回可替换旧状态的全量结果。

物理删除后无法从定义表重放此前的归档事件。离线 SDK 若错过归档且在删除后重连，仅凭时间戳无法确认增量连续性时，按环境返回替换式全量结果，清除本地旧项。若同 Key 已重新创建，全量结果只包含新定义及其有效配置。

定义和配置分别复用 `(ProjectId, UpdatedAt)` 和 `(EnvId, UpdatedAt)` 索引。先筛选变更 Id，避免对全部定义和配置做关联后再计算最大时间。Redis 命中时从当前环境索引读取候选，索引不完整时回源。定义事件需覆盖没有配置的环境，不能只遍历 FlagConfigurations。

#### 游标边界与重连

现有 [PostgreSQL](../../../modules/evaluation-server/src/Infrastructure/Store/PostgresStore.cs)、[MongoDB](../../../modules/evaluation-server/src/Infrastructure/Store/MongoDbStore.cs) 和 [Redis](../../../modules/evaluation-server/src/Infrastructure/Store/RedisStore.cs) 均排除游标所在毫秒。相同毫秒内的第二次变更，或在游标推进后才提交、时间戳较早的变更，都可能被严格大于条件跳过。取最大时间和校验缓存 Revision 无法单独保证增量完整。

仅在能确认游标之后的变更连续可用时使用增量。重连时如果只有毫秒游标且无法排除同毫秒更新、迟提交或漏消息，按环境重新全量同步并明确返回全量事件。全量读取失败时保留原游标并重试，不能把失败当作空增量。Segment 变化仍需走独立的依赖通知和重评估流程，不能只依赖定义与配置的时间变化。

### 5.4 Segment 变更与 Flag 重评估

例如 Test 和 Production 共用项目定义 F001，只有 Test 的规则引用共享 Segment S。修改 S 的成员后，Test 中的用户可能获得不同的 variation。两个环境仍按原有订阅规则接收 Segment 数据，只有 Test 需要为 F001 触发重评估。

#### 反查引用

扩展 [PostgreSQL](../../../modules/back-end/src/Infrastructure/Services/EntityFrameworkCore/SegmentService.cs) 和 [MongoDB](../../../modules/back-end/src/Infrastructure/Services/MongoDb/SegmentService.cs) 的 `GetFlagReferencesAsync(envId, segmentId)`。按 Segment 的实际覆盖范围解析环境，共享 Segment 在每个适用环境分别查找引用。两路使用相同的 Segment 条件类型和 Id 匹配规则。

| 来源 | 反查方式 | 返回的 FlagReference |
| --- | --- | --- |
| Legacy | 查询当前 EnvId 下 FeatureFlags 的 Rules | 原 FlagId、EnvId、Key、Name |
| 项目级 | 从当前 EnvId 已提交的 FlagConfigurations.Rules 查出 DefinitionId，批量关联所属项目的定义 | DefinitionId 作为 FlagId，EnvId 来自配置，Key 和 Name 来自定义 |

按 `(EnvId, FlagId)` 去重，同一 Flag 多条规则引用同一 Segment 时只处理一次。默认配置没有 Rules，无需扫描未配置的定义。引用列表、[归档检查](../../../modules/back-end/src/Application/Segments/ArchiveSegment.cs)和变更通知共用反查逻辑。任一适用环境仍有有效引用时拒绝归档，引用查询失败时不能按零引用处理。展示引用详情时按第 3.3 节过滤，归档检查覆盖全部适用环境，对无权查看的引用只提示仍在使用。

#### 提交后的通知与增量

1. 沿用 [SegmentMessageService](../../../modules/back-end/src/Application/Segments/SegmentMessageService.cs) 的触发条件。创建、归档、恢复和仅修改名称、描述等操作不主动推送 Flag 重评估。直接发布和 Control Plane 均在 targeting 变更提交生效后，按环境生成 `affectedFlagIds`。
2. [OnSegmentUpdatedAsync](../../../modules/back-end/src/Infrastructure/AppService/FeatureFlagAppService.cs) 按来源处理引用。Legacy 沿用 MarkAsUpdatedAsync、缓存和审计流程。项目级 Flag 按 EnvId 和 DefinitionId 批量组合，刷新受影响的缓存和环境索引。即使定义和配置 Revision 均未变化，也要重新评估。Segment 操作记入自身审计，无需写入 FlagDefinition、FlagConfiguration 或生成配置编辑快照。
3. [DataSyncService](../../../modules/evaluation-server/src/Streaming/Services/DataSyncService.cs) 使用订阅 EnvId 和 affectedFlagIds 加载最新已提交 Flag，按用户重新评估并向 Client SDK 推送结果。Server SDK 沿用 Segment 数据同步和本地评估流程。不同环境即使 FlagId 相同也不能混用结果。
4. 项目级 Flag 的评估时间取第 5.3 节有效更新时间与当前规则引用的已提交 Segment.UpdatedAt 的最大值。只在评估输出和缓存索引中使用该值，管理端仍显示定义或配置的实际编辑时间和操作人。全量读取和缓存重建批量加载引用的 Segment，避免逐 Flag 查询。
5. 断线增量从当前环境可见的 Segment 变化中批量反查受影响的 Flag，并入第 5.3 节的候选集合。仅依靠定义、配置的 UpdatedAt 会遗漏这类变化。持久化时间无法区分 targeting 与描述修改时，允许多返回一次最新结果。依赖索引或游标不完整时回源或全量同步。

### 5.5 Control Plane 暂存发布

本节描述新模型的发布设计。现有 Flag 和 Segment 的处理路径见第 5.2 节。定义和每个环境的配置各自独立提交。发布一份定义只暂存一次定义内容，不为每个环境生成待发布的完整 Flag。

#### 发布单位和版本

| 发布单位 | 数据库定位与 Redis 版本键的作用域 | Pending.Value 保存的内容 |
| --- | --- | --- |
| FlagDefinition | 定义类型、ProjectId、DefinitionId | FlagDefinitionValue，包含共享字段、Defaults、生命周期状态和定义自己的版本及操作信息 |
| FlagConfiguration | 配置类型、EnvId、DefinitionId | FlagConfigurationValue，包含开关、targeting、InsightsEnabled 和配置自己的版本及操作信息 |

记录主键和归属保持不变。Value 只保存本次候选业务值，不嵌套 Pending、CommittedVersion 或另一侧的数据。定义和配置可以同时存在 Pending，同一定义在不同环境的配置也能独立发布。

- 每条记录用自己的 Revision 检查编辑冲突，配置记录的 Revision 对外映射为 `ConfigurationRevision`。发布版本沿用[实时发布](../../../modules/control-plane/src/Api/Application/ControlPlane/FeatureFlagChangeMessageHandler.cs#L60)和[数据中心回填](../../../modules/control-plane/src/Api/Application/ControlPlane/DcBackfiller.cs#L466)的时间戳机制，取该记录自身 UpdatedAt 对应的 UTC Unix 毫秒值。`CommittedVersion` 表示最近一次已提交的时间戳，0 表示尚未提交。`Pending.Version` 表示候选时间戳。
- 新模型在生成候选值时对同一记录保证时间单调前进。首次写入取当前 UTC Unix 毫秒，后续取 `ts = max(当前 UTC Unix 毫秒, CommittedVersion + 1)`。将 ts 转回 UTC 时间写入候选值的 UpdatedAt，使同毫秒连续编辑或时钟回拨时仍有 `UnixMs(Value.UpdatedAt) = ts`。定义和各环境配置分别计算，不修改 Legacy 的版本生成规则。
- 未使用 Control Plane 或使用 `BestEffort` 时，业务值、Revision、UpdatedAt 和 `CommittedVersion = ts` 在同一次单记录写入中生效，Pending 为空。只有 `GatedCommit` 需要等待暂存和提交。
- 首次暂存直接插入目标表，保留主键、归属和唯一索引所需字段。即使为满足非空约束已填入候选业务字段，`CommittedVersion = 0` 时也不能将其当作生效数据。定义的 Key 和配置的唯一键从插入时起即参与查重。

#### 实时发布、重试与回填

| 路径 | Redis 版本键和提交指针使用的时间戳 |
| --- | --- |
| GatedCommit 暂存、提交和重试 | 复用 Pending.Version，等于候选值 UpdatedAt 的 Unix 毫秒值 |
| 数据库提升 Pending | 将同一时间戳写入 CommittedVersion，保留候选值的 UpdatedAt |
| Redis 重建、数据中心回填和恢复 | 从已提交记录自身的 UpdatedAt 还原时间戳，与 CommittedVersion 一致。不可使用回填时的系统时间或尚未提交的候选时间 |

[Redis 提交指针](../../../modules/back-end/src/Infrastructure/Caches/Redis/RedisCacheService.cs#L155)只在同一资源内比较时间戳。定义和配置的指针分别使用各自的时间戳。环境索引和 SDK 使用第 5.3、5.4 节的组合评估时间，不能用较新的定义或 Segment 时间推进配置指针。相同评估时间也可能对应不同的版本组合，仍按第 5.3 节校验缓存并处理游标边界。

#### 暂存期间的读取

下表描述 Redis 提交前的读取结果。Redis 指针已推进、数据库尚未提升 Pending 时，使用 Redis 的评估端可能先读到新版本，管理端和数据库回源仍读取旧的已提交状态。两种读取路径都不直接读取 Pending.Value。

| 场景 | 管理端有效视图、评估端与 SDK 的读取结果 |
| --- | --- |
| 首次创建定义，尚未提交 | 列表和总数排除该定义，按 Key 或 Id 读取时不可见，不能为它保存配置 |
| 已有定义修改、归档或恢复待提交 | 仍使用旧定义及其生命周期状态、Tags 和权限目标 |
| 首次创建配置，尚未提交 | 使用已提交定义的 Defaults，ConfigurationId 和 ConfigurationRevision 均返回 null |
| 已有配置修改待提交 | 继续使用原配置及原配置版本 |
| 定义和配置同时待提交 | 分别取两侧最近的已提交值，任一侧提交后重新组合 |

第 5.1 节的分页、开关筛选、权限解析、Segment 反查、增量查询和缓存重建均遵守此规则。首次配置待提交时，当前环境尚无已提交的开启配置，关闭筛选仍应包含该 Flag。配置只能引用已提交定义中的 variation，新增 variation 必须先完成定义发布。提交配置前再次校验定义状态和引用，已归档或删除的定义始终按其生命周期规则处理，配置提交不能使其重新可见。

#### GatedCommit 流程

物理删除沿用单独的删除消息路径，不创建删除 Pending。归档尚未提交时拒绝物理删除。处理迟到的配置暂存或提交消息前，核对原定义仍然存在，已删除时停止发布并清理对应缓存。

1. **写入候选版本。** 在第 4 节的条件上增加 Pending 为空的检查。按本节规则生成一次候选时间戳 ts，以单条条件写入保存 `Pending = { Version: ts, Value }`。已有记录保留已提交业务字段、Revision 和 UpdatedAt。首版每条记录只允许一个待提交变更，后续编辑返回发布中冲突，避免覆盖正在分发的版本。暂存成功仅表示已受理。
2. **按资源暂存。** 扩展 [CommitCoordinatorWorker](../../../modules/control-plane/src/Api/Application/ControlPlane/CommitCoordinatorWorker.cs) 的扫描范围，分别发现两类 Pending。按资源类型、作用域、Id 和候选版本向各数据中心的 Redis 暂存并检查确认。只有全部在线数据中心都持有该资源的同一候选版本时才可提交。缺少确认时保留旧版本并重试，定义发布无需等待各环境配置分别确认。
3. **提交 Redis。** 沿用当前协调器的提交顺序，先向各数据中心广播 Redis Commit，推进对应定义或环境配置的已提交指针，并按第 5.3、5.4 节的评估时间更新索引。指针只能向前推进。组合缓存核对两侧的版本，缺少所需版本时回源，不能把缓存缺失当作默认配置。此时保留数据库 Pending。
4. **提升数据库 Pending。** Redis 提交调用完成后执行 `PromotePending`。以资源标识、预期 Pending.Version 和旧 CommittedVersion 为条件，一次写入提升候选业务值、Revision 和 UpdatedAt，推进 CommittedVersion 并清空 Pending。沿用 Redis 暂存载荷中的时间，重试不重新生成时间戳。条件未命中时重新读取状态，跳过本次通知和历史写入。
5. **发布变更通知。** 仅在本次数据库提升成功后发布对应版本的变更。按第 5.2 节将定义变更分发到项目各环境，配置变更只通知目标环境。按第 3.4 节记录一次审计和快照。

#### 中断与恢复

- Redis 暂存或提交期间中断，或 Redis 指针已推进但数据库尚未提升时，协调器可通过扫描 Pending 重新发现待提交版本。对同一版本重复执行 Redis Commit 不回退指针，已指向目标版本的节点无需再次推进。随后重试带版本条件的数据库提升。
- 数据库提升成功后 Pending 已清空。若此后通知丢失或部分数据中心缓存落后，按第 5.2、5.3 节从已提交数据恢复缓存并重新同步。历史记录缺失按第 3.4 节处理。
- Redis 和数据库之间没有原子提交保证。恢复期间允许短暂的版本差异，迟到消息和旧快照不能覆盖已推进的版本。整个过程无需跨环境写配置或引入数据库事务。

### 5.6 新环境的 Redis 缓存初始化

项目已有 Flag 时，新环境从创建起就能读取这些定义。当前 [OnEnvironmentAdded](../../../modules/back-end/src/Application/Environments/OnEnvironmentAdded.cs) 只初始化密钥缓存，而 [RedisStore](../../../modules/evaluation-server/src/Infrastructure/Store/RedisStore.cs) 和 [GatedCommitRedisStore](../../../modules/evaluation-server/src/Streaming/ControlPlane/GatedCommitRedisStore.cs) 都依赖环境 Flag 索引。仅写入密钥会让首次连接的 SDK 误以为该环境没有 Flag。

#### 初始化流程

1. 环境保存成功后，由 OnEnvironmentAdded 按 EnvId 触发一次初始化，与环境拥有的密钥数量无关。未启用 Redis 时跳过此步骤，直接按第 5.1 节读取数据库。
2. 从环境解析 ProjectId，批量读取所属项目已提交的定义，沿用 SDK 全量同步的可见性和归档规则。新环境没有配置时在内存应用 Defaults。若初始化期间已有人保存配置，按当前环境已提交的配置组合。其他环境的 Legacy 和配置均不参与。
3. 按第 5.3、5.4 节批量写入当前环境的有效 Flag 缓存和 `FlagIndex(EnvId)`。使用原有评估时间作为索引分数，不能用初始化时间重置所有 Flag 的版本。GatedCommit 复用已提交定义的版本和指针，未配置的环境无需创建配置版本或 Pending。
4. 初始化期间继续接收正常变更。按版本保护缓存写入，完成前核对并补齐期间新增或更新的记录，移除已删除的旧项。确认当前环境仍存在且本地缓存和索引完整后，最后写入该环境的就绪标记。重复执行不能用默认值覆盖较新的配置，也不能恢复已删除的 Flag。

直接使用 Redis 时，复用 [RedisPopulatingService](../../../modules/back-end/src/Infrastructure/Caches/Redis/RedisPopulatingService.cs) 的缓存构建逻辑，支持按单个 EnvId 初始化。启用 Control Plane 时，由控制平面将初始化任务分发至各数据中心，复用 [DcBackfiller](../../../modules/control-plane/src/Api/Application/ControlPlane/DcBackfiller.cs) 的按数据中心回填能力。每个数据中心独立确认本地就绪，离线数据中心恢复后再回填。初始化不重新发布共享定义，不写 FlagConfigurations，不产生逐个 Flag 的审计、版本快照或 Webhook。

#### 首次读取和失败恢复

就绪标记按 EnvId 保存在各数据中心本地 Redis，区分尚未初始化、部分写入和确实为空的环境。即使项目中没有可见 Flag，也要在成功完成读取后标记就绪。密钥已可用或 Redis 连接正常都不能证明环境索引已完整。

| 本地状态 | 读取行为 |
| --- | --- |
| 初始化完成 | 按环境索引读取，允许已确认的空结果 |
| 标记缺失、初始化失败或检测到缓存缺项 | 触发该环境的初始化或修复，合并同一环境的并发请求。可访问权威数据源时按第 5.1 节回源 |
| 无法回源且本地尚未就绪 | 返回可重试的同步失败，保留客户端已有状态和游标，不能发送空的或部分的成功全量结果 |

初始化中断时保留未就绪状态，重试按当前已提交数据重建。环境删除、缓存清空或重建开始时一并清除对应的就绪标记。初始化事件丢失时，首次读取也能触发恢复。

## 6. 部署与版本升级

本次升级不转换或合并已有 Legacy Flag。后续如需将 Legacy Flag 转为项目级 Flag，另行设计和实施。

1. 盘点现有环境和 Flag 关系，报告孤立记录、环境内重复 Key 及大小写差异。备份现有配置和历史。不同环境同名的 Legacy Flag 可以继续独立存在。
2. 新增定义和配置存储及索引。按第 3.4 节扩展 AuditLog 和 FlagRevision，PostgreSQL 和 MongoDB 的 AuditLogId 唯一索引只覆盖有值的快照。保留原有 Legacy 数据、Id、Revision、时间戳、实验和任务引用。无需拆分旧快照、回填旧日志的 ProjectId 或逐环境创建配置。
3. 先部署兼容两种模型的读取端、缓存重建和消费者。PostgreSQL 为 Trigger 增加可空的 env_id 列，MongoDB 兼容 EnvId 缺失。已有 Trigger 无需回填或重新签发 Token。先升级 Trigger 管理端和执行端，再允许创建项目级 Flag 的 Trigger。使用 GatedCommit 的部署还需先升级协调器及各数据中心的暂存和恢复逻辑，确认能识别两类资源及各自的版本键。部署新写入端时停止旧实例接收写入，排空在途请求，禁止旧队列重放新增 Legacy。新版本在所有项目执行同一规则。
4. 升级时复用第 5.6 节的就绪检查。已有环境按第 5.1 节重建完整的 Legacy 和项目级 Flag 索引后再标记就绪。采用分批回填，避免升级后所有环境在首次请求时集中回源。
5. 同步更新 Web UI、OpenAPI 说明和调用方升级指引。检查 Terraform Provider、MCP 及自动化脚本中的逐环境创建和删除流程，改为每个项目创建一次，再按环境配置开关和规则。项目级 Flag 的 Tags 按项目维护，逐环境调用 PUT 会替换同一组共享标签。Legacy 仍可逐环境设置。说明共享操作的影响范围、权限变化、版本参数及创建后开启失败的处理。
6. 验证旧 Flag 评估结果不变，原环境创建接口只创建项目级 Flag，新 Flag 在无配置环境可见。已有项目级数据后，回退应保留能读取新模型的版本，避免旧读取器漏掉新 Flag。

## 7. 验收

- 项目已有 100 个正常的项目级 Flag，Test 另有 Legacy 和自定义配置。新建 Production 后首次 SDK 全量读取应包含全部 100 个项目级 Flag，均按 Defaults 生效，不包含 Test 的 Legacy 或配置。核对数据库没有新增环境配置或逐个 Flag 的历史记录。
- 验证空项目、多密钥环境、初始化事件丢失、首次读取早于初始化完成、批量写入中断和数据中心离线恢复。仅已确认无数据时才能成功返回空全量。初始化期间并发修改定义或开启当前环境的 Flag，重试后缓存结果应与数据库全量读取一致。
- 对定义和环境配置分别验证首次发布、同毫秒连续编辑和时钟回拨。候选时间戳与候选 UpdatedAt 一致，提交后 CommittedVersion 与已提交 UpdatedAt 一致。重试、Redis 重建和数据中心回填复用原时间戳，旧快照不能回退指针，回填后的下一次正常发布仍能推进指针。
- 按第 4.4 节逐项核对 Legacy 的旧请求和返回类型。对项目级 Flag 验证定义编辑仅更新 revision，环境编辑仅更新 configurationRevision，bool 接口重新读取后获得正确版本。旧客户端只传定义 revision 时不能更新项目级配置。
- 验证请求体及 PATCH 请求头的缺失、显式 null、无效 GUID、正确版本和过期版本。参数错误不得触发首次插入，冲突返回 409。未配置且无需写入时不产生配置记录，GatedCommit 尚未提交时不泄露候选版本。
- 同一项目级 Flag 在 Test 和 Production 分别创建审批、草稿和定时任务。验证待处理列表、总数和详情按环境隔离，跨环境审批列表能正确匹配各自配置。仅有 Test 权限时不能查看或处理 Production 记录。
- 交叉使用两个环境的审批、草稿或任务 Id，确认在任何状态更新前拒绝操作。分别验证手动应用、定时执行和重试只改变目标环境，版本过期或同 Key 重建时不误写、不标为已应用。已有 Legacy 审批和任务无需回填即可继续执行。
- 验证旧 Legacy Trigger 无需回填即可列出和执行，旧客户端仅传 TargetId 为 Legacy 新建 Trigger 时自动保存正确的 EnvId。项目级 Flag 缺少 EnvId 或指定其他项目的环境时拒绝创建和查询。
- 为同一项目级 Flag 在 Test 和 Production 分别创建 Trigger，验证列表、编辑、重置 Token、删除及执行均按环境隔离。Test 默认关闭时执行关闭不插入配置，首次开启仅新增 Test 配置。删除 Flag 后重用 Key，旧 Token 不得操作新 Flag。
- 在 PostgreSQL 和 MongoDB 复现第 3.2 节的 all-tags 示例。验证同名标签跨来源去重、大小写不同的标签保留、未配置环境可见共享标签、归档及清空标签后的结果正确。排除其他环境的 Legacy、其他项目、无权查看及尚未提交的新定义。
- 通过 PUT 和 PATCH 修改 Legacy 标签时，其他环境同 Key 的标签不变。修改项目级标签时，各环境读取和筛选结果同步变化，配置记录保持不变。仅有环境编辑权限时不得修改共享标签。
- 在 PostgreSQL 和 MongoDB 验证第 4.3 节示例。项目影响检查覆盖未保存配置的环境，排除其他项目及同 Key 的 Legacy，隐藏无权查看的实验详情。共享变更不新增实验拦截，关闭 Insights 只检查目标环境。
- 验证 ObservationEnd 为空、晚于、等于和早于检查时间的边界，以及无运行记录和多次运行的情况。首次保存、复制和恢复导致 Insights 从开启变为关闭时，命中保护规则应拒绝写入，配置版本保持不变。
- 验证未归档或归档尚未提交时不能删除。归档保留 Key 和配置，恢复后沿用原 FlagId 和环境规则。并发恢复成功后，旧删除请求不能清理配置。
- 验证 PostgreSQL 级联删除和 MongoDB 清理失败重试。删除后保留历史但不能从快照恢复。重新使用同 Key 时生成新 Id，不继承旧配置、历史或待发布变更。旧消息和清理重试不影响新 Flag。
- 模拟 SDK 离线期间先归档再删除，分别验证未重建和同 Key 重建两种情况下重连后的结果与直接全量读取一致。
- 按第 5.5 节覆盖首次创建、已有记录更新和两侧同时 Pending。分别验证定义先提交和配置先提交，未提交的 variation 不能被配置引用。验证首次配置暂存期间默认关闭筛选、总数、权限和 SDK 结果一致。
- 对定义和配置分别验证 GatedCommit 的调用顺序为 Redis Commit → 数据库 PromotePending → 发布通知。在线数据中心缺少暂存确认时保留旧值，数据库提升未命中时不发布过期通知。验证直接发布和 BestEffort 不产生 Pending。
- 分别在 Redis 提交后、数据库提升前，以及数据库提升后、通知前重启协调器。前者通过 Pending 扫描继续提交，后者通过已提交数据恢复同步。验证重复提交和迟到消息不回退版本，审计和快照不重复，配置提交只影响目标环境。
- 验证未配置的项目级 Flag 能按定义 Key 和 Tags 完成环境权限匹配，权限查询不创建配置。验证仅有环境权限、仅有定义权限、跨组织请求、混合字段 PATCH 和 Tags 变更后的权限收回。拒绝操作不得产生业务写入。
- 验证 Legacy 和项目级 Flag 同时引用 Segment、同一 Flag 多处引用、共享 Segment 仅部分环境有引用及归档拦截。无权查看其他环境时不能从引用列表或错误详情获取其 Flag 信息。
- 在直接发布和 Control Plane 下验证 Segment targeting 提交后，只有引用环境的相关 Flag 触发重评估。对比 Client SDK 实时推送、断线增量和 Redis 重建后的全量结果。项目定义及环境配置的内容、Revision、UpdatedAt 和快照数量保持不变。
- 在 PostgreSQL 和 MongoDB 验证第 3.4 节示例。一次定义编辑仅产生一条项目审计和一份定义快照。Test 历史可见授权的项目变更，列表、总数、最近修改人和详情均不泄露 Production 的配置变更。
- 验证旧日志和旧快照无需回填即可读取。恢复 Test 配置不改变项目定义及 Production 配置，恢复定义不覆盖环境配置。拒绝越权、过期版本和无效引用。模拟快照写入失败，确认日志仍可见，重试不会重复创建历史版本。
- 验证第 5.1 节混合列表的总数、排序、分页和关闭筛选。逐 Key 查询、缓存回源和列表返回的身份、规则及开关状态应一致。
- 在 PostgreSQL 和 MongoDB 中创建项目级 Flag `Checkout`，分别用 `Checkout`、`checkout` 和 `CHECKOUT` 查询，确认返回同一 FlagId 和原始 Key `Checkout`，权限判断及分桶结果一致。同项目重复创建不同大小写的 Key 应冲突，其他项目可独立使用。Legacy 的按 Key 查询行为保持不变。
- 在数据不变时，分别验证 IsEnabled 未指定、true 和 false 的总数、顺序和内容。从 PageIndex = 0 开始逐页核对 Key 升序和默认创建时间降序，覆盖两类 Flag 交错、创建时间相同、无匹配和页码越界，确保无重复、无遗漏。
- 验证未指定 IsEnabled 时分页前不查配置，指定时只检查开启配置是否存在。两种情况下都只批量加载本页的配置详情。组合 Tags 和关闭条件时，确认结果包含当前环境已关闭的 Flag，以及当前环境未配置、其他环境已开启的 Flag。
- 验证其他环境的 Legacy 不可见、配置缺失与读取失败可区分、双来源冲突不会静默覆盖。一次增量中多个 Legacy 变更和项目定义变更都能送达。

- 零环境项目需先创建环境。对单环境和多环境项目，用原创建接口省略 IsEnabled 或传 false 时只插入一条定义，传 true 时仅额外创建请求环境的开启配置。创建环境、读取列表和 SDK 全量同步均不产生配置记录。
- 验证缺少项目创建权限或请求开启但缺少 Toggle 权限时无写入。模拟定义已提交但配置失败及 GatedCommit 超时，确认响应反映实际阶段，重试不重复创建定义或覆盖并发配置。
- 通过相同环境路由分别修改、归档、恢复及删除两类 Flag，确认 Legacy 只影响原环境，项目级定义影响所有环境，开关和规则只影响目标环境。篡改 Scope 或 ProjectId 不能改变写入目标。
- Test 和 Production 返回相同的项目定义 Id 作为 FlagId。首次编辑 Test 无需回传 ConfigurationId，保存后仅 Test 返回非空配置 Id 和版本。后续更新保持配置 Id 不变。并发首次保存和过期版本更新均不会覆盖已有配置。
- 读取 Test 配置后修改定义描述或 Production 配置，仅提交原 Test 的 ConfigurationRevision 即可保存合法变更。若另一人已修改 Test 配置，同一请求应返回版本冲突。即使版本匹配，权限已撤销、定义已归档或引用无效时也应拒绝写入。
- 同一 FlagId 在两个环境设置不同规则，验证实验绑定、按 Id 批量回源、Segment 通知、缓存和暂存发布均按 EnvId 隔离。客户端传入其他环境的 ConfigurationId 不能改变写入目标。
- 修改项目定义后，所有环境配置的内容、行数、Revision 和 UpdatedAt 保持不变。已配置和未配置环境都能通过增量同步看到新值。
- 复现第 5.3 节示例，核对组合时间、操作人、SDK 毫秒时间戳和 Redis 分数。以 10:05 为游标读取最后一行的状态，Test 只收到 10:10 的组合结果，Production 只收到一次 10:15 的组合结果。以 10:10 为游标时只有 Production 命中。
- 验证同毫秒二次编辑、旧时间戳延迟提交、Redis 索引缺失和断线重连。无法确认连续性时返回全量事件，客户端最终状态与直接全量读取一致，失败时不推进游标。
- 并发创建同 Key 只成功一次。旧 API、复制、导入、MCP、延迟重试均不能创建 Legacy。已有 Legacy 仍能单独编辑。
- 用升级前的请求格式切换 Legacy 开关，无需提交版本。修改 Legacy targeting 时，过期 Revision 仍触发冲突。验证删除后到达的旧编辑请求不能重建记录，编辑也不能修改 Key 或环境归属。
- 验证环境权限无法修改共享定义，复制不会带入不可用 Segment，环境任务无法覆盖项目字段。
- 验证归档、删除、Tags 过滤、缓存失效、漏消息重连、同毫秒更新和乱序消息。覆盖 PostgreSQL、独立 MongoDB、Redis 开关和控制平面开关。
- 版本升级前后抽样比较 Legacy 的返回值、分桶和实验关联。确认仅物理删除清理关联配置，日常定义变更不跨环境写配置，无项目创建模式开关、无新增数据库事务依赖。

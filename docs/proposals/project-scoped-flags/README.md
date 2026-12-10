# 项目级 Flag 定义、环境配置与渐进迁移

> 状态：设计草案。日期：2026-12-08。本文不包含实现或数据库迁移脚本。
>
> 已确认方向：已有 Flag 保持环境级；新模型中的 Flag 定义属于 Project，开关和 targeting 属于 Environment。旧 Flag 不在版本升级时自动合并。
>
> `ExptIncludeAllTargets` 将由另一 PR 移除，本文不将其纳入新模型、兼容逻辑或迁移任务。

## 1. 目标与边界

新建 Flag 时，在项目内创建一份定义，所有环境共享 Key、名称、描述、Tags、返回类型和 variations；各环境独立配置开关、关闭返回值、用户定向、规则和默认分配。

第一阶段同时支持两种业务语义：

- **Legacy Flag**：已有环境级 Flag，保持原有编辑和运行行为。
- **Project Flag**：项目定义及其各环境配置；修改共享定义影响项目内各环境。

这是兼容迁移模型，不是要求用户立即将所有历史数据统一成项目级模型。后续提供显式升级入口，可长期保留无法安全合并的 Legacy Flag。

不在本次范围：改变 Segment 作用域、重构 SDK 协议、重新分配百分比流量、改写历史实验结果、自动重命名业务 Key。本文参考 LaunchDarkly 的产品层级，不声称其内部存储采用同一设计。

## 2. 当前实现约束

当前源码中的关键依赖如下；实现前应再次核对届时合并后的主干：

| 当前实现 | 对设计的约束 |
| --- | --- |
| [FeatureFlag](../../../modules/back-end/src/Domain/FeatureFlags/FeatureFlag.cs) 同时包含 EnvId、定义、targeting、Revision、CommittedVersion 和 Pending | 不能仅把 EnvId 改成 ProjectId |
| [CreateFeatureFlag](../../../modules/back-end/src/Application/FeatureFlags/CreateFeatureFlag.cs) 按环境查重和创建 | 新增项目创建命令，并处理旧接口兼容 |
| [FlagPermissionGuard](../../../modules/back-end/src/Application/FeatureFlags/FlagPermissionGuard.cs) 按环境和 Key 解析权限 | 项目定义编辑必须新增项目权限边界 |
| 草稿、审批、定时任务和实验引用环境级 FlagId；Trigger 引用 TargetId | 保留现有环境记录 Id 的含义 |
| [MongoDbStore](../../../modules/evaluation-server/src/Infrastructure/Store/MongoDbStore.cs) 和 [PostgresStore](../../../modules/evaluation-server/src/Infrastructure/Store/PostgresStore.cs) 直接读取环境级完整 Flag | 评估端应继续读取完整已提交快照，不能临时拼接不一致版本 |
| [OnFeatureFlagChanged](../../../modules/back-end/src/Application/FeatureFlags/OnFeatureFlagChanged.cs) 处理缓存、历史和消息 | 拆分定义不能绕过现有发布路径；还需可靠任务机制 |
| [FlagCopyHelper](../../../modules/back-end/src/Domain/FeatureFlags/FlagCopyHelper.cs) 已处理环境专属和共享 Segment | 保留现有 Segment 引用限制，不自动跨环境复制 Segment ID |

## 3. 数据所有权

| 数据 | Legacy Flag | Project Flag |
| --- | --- | --- |
| Key、Name、Description、Tags | 环境记录 | 项目定义 |
| VariationType、Variations | 环境记录 | 项目定义 |
| IsArchived | 环境记录 | 项目定义，环境中保留已发布状态 |
| IsEnabled | 环境记录 | 环境配置 |
| DisabledVariationId | 环境记录 | 环境配置 |
| TargetUsers、Rules、Fallthrough | 环境记录 | 环境配置 |
| InsightsEnabled | 环境记录 | 环境配置 |
| Revision、CommittedVersion、Pending | 环境记录 | 环境发布状态 |
| 草稿、审批、定时任务、Trigger、实验绑定 | 环境记录 | 仍绑定环境配置；共享定义变更走独立流程 |

关闭与不存在不是同一个状态：关闭返回 DisabledVariation，缺失返回调用方 fallback。迁移不能用“默认关闭”模拟“原来不存在”。

项目级 Key 和 VariationType 在创建后不可修改；更换类型应创建新 Flag。Variation 的 Id 是稳定身份，修改 value 是一次影响所有相关环境的运行变更，不能当作纯元数据编辑。

## 4. 逻辑与物理模型

```mermaid
erDiagram
    PROJECT ||--o{ FLAG_DEFINITION : owns
    PROJECT ||--o{ ENVIRONMENT : owns
    FLAG_DEFINITION o|--o{ ENVIRONMENT_FLAG : defines
    ENVIRONMENT ||--o{ ENVIRONMENT_FLAG : configures
    FLAG_DEFINITION ||--o{ DEFINITION_VERSION : versions
```

ENVIRONMENT_FLAG 的 DefinitionId 为空时表示 Legacy；不为空时表示项目定义的一份环境配置。DefinitionId 非空但定义找不到是完整性错误，不能自动退回 Legacy 模式。

### 4.1 FlagDefinition：项目级定义

新增 PostgreSQL `flag_definitions` / MongoDB `FlagDefinitions`：

```text
FlagDefinition {
    Id: Guid
    ProjectId: Guid
    Key: string
    NormalizedKey: string
    Name: string
    Description: string
    Tags: string[]
    VariationType: string
    Variations: [{ Id, Name, Value }]
    IsArchived: bool
    DefinitionVersion: long
    EnvironmentDefaults: {
        IsEnabled: false
        DisabledVariationId: string
        EnabledVariationId: string
        InsightsEnabled: bool
    }
    Lifecycle: Provisioning | Active | Deleting | Deleted
    CreatedAt / CreatorId / UpdatedAt / UpdatorId
}
```

EnvironmentDefaults 只用于初始化新环境配置，不是运行时继承。修改模板不改变现有环境。默认不复制 TargetUsers、Rules 或 Segment 引用，新环境初始关闭。

每个已接受的定义版本另外保存不可变快照 `FlagDefinitionVersion(DefinitionId, Version, Snapshot, ChangeId)`。发布任务必须引用确切版本，不能在重试时读取 latest。定义当前版本表示已接受的目标版本，不表示所有环境已应用。

### 4.2 EnvironmentFlag：环境配置与兼容快照

第一阶段保留现有 `feature_flags` / `FeatureFlags`，不改表名，也不改变现有 Id。

```text
EnvironmentFlag（第一阶段仍使用现有 FeatureFlags 存储） {
    Id: Guid                         // 原 FeatureFlag.Id；不是 DefinitionId
    EnvId: Guid
    ProjectId: Guid                  // 从 Environment 关系获得，不信任调用方
    DefinitionId: Guid?              // null = Legacy
    NormalizedKey: string            // 与项目定义采用相同的 Key 标准化规则
    ConfigVersion: long             // 环境配置并发版本
    AppliedDefinitionVersion: long? // 完整已提交快照使用的定义版本

    IsEnabled
    DisabledVariationId
    TargetUsers
    Rules
    Fallthrough
    InsightsEnabled

    Key / Name / Description / Tags
    VariationType / Variations / IsArchived
                                     // Legacy：权威数据；Project：已提交定义快照
    Revision / CommittedVersion / Pending
    CreatedAt / CreatorId / UpdatedAt / UpdatorId
}
```

Project Flag 的共享字段只允许定义发布流程更新。环境写入处理器采用字段白名单，不能接受整个旧对象的覆盖写入。保持 ORM 并发保护，并增加对 DefinitionVersion、ConfigVersion 的条件检查。

这是有明确所有权的物化快照，不是两份可自由编辑的定义。初期保留完整文档减少评估端和 SDK 改动；未来可拆分独立配置表与快照表，但不作为此次上线前置要求。

### 4.3 两张业务表直接校验

不新增 Key 占用登记表。直接查询 `FlagDefinitions` 和 `FeatureFlags`，结合项目级事务并发控制保证跨表唯一性。定义版本、发布和迁移任务仍作为历史与恢复数据保留，不承担 Key 登记职责。

同项目、不同环境可以继续存在同 Key 的 Legacy Flag；它们只在展示和迁移报告中分组，不增加持久化分组实体，也不表示共享业务定义。

| 约束 | 用途 |
| --- | --- |
| Definition 唯一 `(ProjectId, NormalizedKey)` | 避免重复项目定义 |
| EnvironmentFlag 唯一 `(EnvId, NormalizedKey)` | 一个环境、一个 Key 只解析到一条记录 |
| EnvironmentFlag 非空唯一 `(DefinitionId, EnvId)` | 一个定义在一个环境只有一份配置 |
| DefinitionVersion 唯一 `(DefinitionId, Version)` | 历史快照和重试定位 |
| EnvironmentFlag 普通索引 `(ProjectId, NormalizedKey, DefinitionId)` | 快速检查项目内同 Key 的 Legacy Flag |

对 `(DefinitionId, EnvId)`，PostgreSQL 使用部分唯一索引，MongoDB 使用 partialFilterExpression 的唯一索引，仅约束 DefinitionId 非空记录。其他唯一索引按表中范围建立。外键／校验保证 EnvId 属于 ProjectId、DefinitionId 也属于同一 ProjectId；MongoDB 在应用事务中做对应校验。

Key 继续保留原始大小写供 SDK 使用；NormalizedKey 使用统一的非区域性大小写折叠。当前 Key 字符集是 ASCII，可使用固定 ASCII 小写规则。建立唯一索引前先报告现存重复，不能通过删除或自动改名解决。

项目级新 Flag 的 Key 若存在任何同项目同 Key Legacy Flag，返回冲突及用户有权限查看的冲突环境，不允许依靠“Project 优先”或“Legacy 优先”覆盖。查询必须包含归档数据；项目定义还须包含 Provisioning、Deleting 和 Deleted 状态，不能只查 Active。

### 4.4 项目级事务并发控制

两张表各自的唯一索引不能防止“项目定义创建”和“Legacy 创建”同时查空后分别写入。因此所有改变 Key 归属的入口必须使用同一协议：开始事务 → 取得项目级并发控制 → 查重 → 写入业务数据及必要任务 → 提交。

| 数据库 | 并发控制方式 |
| --- | --- |
| PostgreSQL | 在同一事务内先对 Project 行执行 `SELECT … FOR UPDATE`，然后查询两张业务表并写入。使用 READ COMMITTED，让取得锁后的查询看到前一事务的提交；若使用更强隔离级别，必须处理序列化失败并重试整个事务 |
| MongoDB | 在支持多文档事务的部署上，同一事务内首先对 Project 的 `FlagCatalogVersion` 执行 `$inc`，再查重和写入。并发操作通过同一 Project 文档发生写冲突；冲突后使用新事务重新查重，不能复用旧查询结果 |

`FlagCatalogVersion` 是新增在现有 Project 上的内部并发字段，不是 Flag 定义版本，也不保存 Key 清单。MongoDB 提交结果未知时按照驱动事务协议处理，并用幂等请求／OperationId 判断是否已成功，不能盲目重复创建。重试需有上限，耗尽后返回可重试冲突。

该协议覆盖新旧 API 创建、产生新 Flag 的复制／克隆、导入、MCP、显式升级及改变命名空间的删除／恢复操作。新建或删除环境也采用相同项目事务边界协调环境集合。所有服务实例、后台任务和迁移工具都必须遵守；进程内锁或非原子的“先查再写”不能替代它。

锁只覆盖短事务，不跨越消息发送、多环境发布或用户审批。普通开关和 targeting 编辑不取得项目锁，继续使用环境版本控制。迁移和发布期间对单个 Flag 的写入限制由持久化任务状态及环境 CAS 实现，不能把项目数据库事务一直保持到发布完成。

本简化方案要求 MongoDB 多文档事务；不支持事务的部署不启用新模型。若未来必须支持，应单独设计并验证替代方案，不能仅用一个项目计数器加事务外写入宣称等价。

## 5. 创建、编辑和生命周期

### 5.1 新建项目级 Flag

1. 校验项目权限、variations 和初始化默认值。
2. 在项目事务并发控制下，先检查项目定义是否存在同 Key（包括软删除记录），再检查项目内是否存在同 Key Legacy Flag；均不存在才保存 Provisioning 定义、不可变版本和初始化任务。幂等请求 ID 关联任务；相同请求重试恢复原操作，不把无关同 Key 请求当成成功。
3. 为所有有效环境建立环境记录；每条记录分配独立 Id，默认关闭，创建完整候选快照。
4. 按环境提交并发布；所有配置记录初始化完成后将定义标记 Active。传播进度与结构初始化状态分别展示。
5. 超时或部分失败返回 operationId 及 pending/failed 状态；重试复用原任务，不能产生第二个 Flag。

新环境创建也必须初始化全部项目级 Flag，Legacy 不自动复制。两种创建操作遵循 4.4 的项目事务协议：后提交的创建操作负责登记与先提交对象的配置配对任务，包括正在初始化的环境和 Provisioning 定义，排除已删除对象；以 `(DefinitionId, EnvId)` 幂等执行，并辅以对账任务，防止同时创建导致漏配。新环境初始化完成前不签发可用 SDK 凭证、不宣告就绪；失败可以继续重试。

Project Flag 应在所有有效环境有配置；异常缺失时告警并修复，不在评估请求内随意构造默认配置。

### 5.2 编辑定义与环境配置

- 定义接口只修改共享字段，并要求 expectedDefinitionVersion。
- 环境接口只修改环境字段，并要求 expectedConfigVersion 和客户端所依据的 definition version。
- 第一阶段同一 Flag 同时只允许一个影响运行的定义发布；发布期间短暂阻止该 Flag 的环境变更和自动任务执行，避免旧定义下的 targeting 覆盖新快照。单纯项目元数据编辑也需版本排序。
- 长期可实现自动重基环境配置，但不是首版要求。发布卡住时必须允许诊断、重试或显式补偿，不能通过超时解除版本约束。
- 删除 variation 前检查所有环境配置、未完成草稿、审批、定时变更和实验引用；首版拒绝删除被引用项，要求先处理引用。
- 运行中的实验所使用的 variation 值不能被共享编辑静默改变；首版阻止相关值修改，要求先结束实验或另建 Flag。

环境间复制 Project Flag 只复制配置，并校验目标环境的 Segment 可用性。禁止将复制操作隐式变成创建 Legacy 副本。克隆默认创建新的项目级 Flag，要求项目权限；只将明确选定、验证通过的配置复制到明确指定环境。

### 5.3 归档与删除

Project Flag 归档和删除为项目级操作，要求项目权限，并检查所有环境的运行实验和未完成变更。环境停用使用 IsEnabled，不通过删除环境配置实现。

归档发布到所有环境的已提交快照；删除需要各环境的删除事件／tombstone、缓存清理及历史关联保留。项目定义依次转为 Deleting、Deleted，首版保留软删除定义及其唯一索引，不开放同 Key 立即复用，不增加独立占用记录。删除任务完成前不能物理清除定义。

Legacy 保留原环境级删除语义；删除也在项目事务协议内完成。只有两张业务表中都不存在冲突记录后，Key 才能重新用于创建。旧任务和消息必须按资源 Id、环境及发布版本识别目标，不能仅按 Key 命中新创建的资源；若这项保护未满足，须暂缓该 Key 的复用。项目定义软删除保留与评估端删除 tombstone 是不同用途的数据。

## 6. 发布与一致性

每个发布操作记录 `ChangeId、DefinitionId、TargetDefinitionVersion、OperationType`，并为各环境记录 `EnvironmentFlagId、ExpectedConfigVersion、Status、Attempts、Error`。

```text
保存目标定义版本和可靠任务
  → 校验并生成各环境完整候选快照
  → 沿用各环境发布路径 stage / commit
  → 更新缓存、广播和环境应用版本
  → 汇总所有环境结果
```

必须保证：

1. 定义与可靠任务原子持久化；不能“数据库成功、消息丢失”。
2. PostgreSQL 和 MongoDB 均将业务写入与 outbox／可靠任务放入同一数据库事务；MongoDB 必须使用支持多文档事务的部署。此要求同时服务于 4.4 的跨表查重与可靠发布，不能假设当前独立仓储调用天然构成事务。
3. 快照明确绑定 `(DefinitionVersion, ConfigVersion)`，Pending 中也携带完整绑定。CommittedVersion 沿用发布版本体系，不直接等于 DefinitionVersion。
4. 当前定义更新不能透过数据库 join 提前泄漏到 committed 读。数据库回源、Redis 重建、全量同步、增量同步和控制平面均只消费已提交快照。
5. 幂等消费并拒绝旧版本覆盖新版本；定义修改涉及所有环境，相关 UpdatedAt、Revision 和发布通知均需更新，不能只改定义表。
6. API 区分“请求已接受”和“已完成发布”；不能因部分环境成功就宣称全项目成功。
7. 保证单环境快照一致；不承诺所有环境、所有 SDK 同时切换。超时是结果未知，不等同于确认失败。

无控制平面模式也必须提供相同的 committed 可见性语义。已有 [Flag/Segment 可靠性提案](../flag-segment-change-reliability-enhancement/README.md) 尚属草案，本设计选择可靠持久任务和显式异步状态；实施前需统一两个提案的提交及 API 成功边界，不能默认基础设施已经完成。

## 7. 兼容策略

### 7.1 SDK 与评估服务

SDK 继续以环境凭证获取该环境内完整 Flag，无需感知 DefinitionId。保持原 Id、Key、variation value 和 targeting 格式。管理模型新增字段不要求 SDK 协议升级。

“SDK 不需改协议”不等于服务端无需改动：所有直读存储、缓存重建、控制平面 stage/promote 和删除处理都需要审计，确保新字段不会丢失且不会暴露 Pending。

### 7.2 管理 API

以下为逻辑接口形态，最终路由前缀遵循现有 API 约定：

| 接口 | 语义 |
| --- | --- |
| `POST /projects/{projectId}/flags` | 新建项目级定义及环境配置 |
| `PATCH /projects/{projectId}/flags/{definitionId}` | 修改共享定义 |
| `GET /projects/{projectId}/flags` | 列出项目定义及 Legacy 分组，并按权限过滤环境状态 |
| 现有环境 GET/list | 返回该环境内 Legacy 和 Project Flag 的完整兼容视图 |
| 现有环境 toggle/targeting | 两种模型均只作用于当前环境 |
| 现有环境通用 PATCH | Legacy 保持原行为；Project 若包含共享字段则整体拒绝，不部分应用 |
| 现有环境归档／删除 | Legacy 保持原语义；Project 返回需使用项目级操作的明确错误 |

**旧创建接口例外必须显式定义。** 为兼容已有自动化，过渡期旧版本环境级 POST 可继续创建 Legacy，遵循两张业务表查重和项目事务协议且标记 deprecated。新版 UI、项目 API、MCP 和导入工具全部默认创建 Project Flag；不能默默把旧 POST 扩大到全项目。

因此，“新 Flag 属于 Project”适用于新入口；兼容期旧 API 是明确例外。如果要求上线日起绝不产生新 Legacy，应禁用旧 POST，并接受这是破坏性变更。建议首版采用兼容期，再由版本策略移除例外。

旧 API 在项目事务内先检查是否存在同 Key 项目定义，再检查目标环境是否存在同 Key Flag；均不存在则创建 Legacy。其他环境已有同 Key Legacy 不构成冲突，完全未使用的 Key 也可创建。遇到任意状态的项目定义则拒绝，不能退回 Legacy 创建。已有旧版本服务不能绕过新检查继续写库，启用新模型之前必须完成所有写入服务升级。

读响应可增加管理字段 `scope、definitionId、appliedDefinitionVersion、publicationStatus`，scope 根据 DefinitionId 推导，不作为独立可写持久字段。明确区分当前目标定义与某环境已发布快照，不用旧环境值伪装成最新项目定义。

### 7.3 权限、审计和自动任务

项目定义编辑使用新的项目级权限；原有环境权限仅允许环境配置操作。不自动把 Test 管理员升级为项目定义管理员。权限迁移采用保守映射，由现有项目／组织管理权限获得共享定义管理能力。

项目操作涉及受保护环境时，定义发布审批必须覆盖这些环境的保护要求，不能通过项目接口绕过生产审批。未获授权的环境详情不出现在冲突、差异或发布错误中。

新项目定义变更有项目级审计；各环境应用事件关联同一 ChangeId。保留现有环境 FlagId 对草稿、Trigger、实验和历史的关联。新草稿必须区分定义变更与环境变更，禁止在一个环境审批单中偷偷加入共享字段。

旧草稿、定时任务执行时重新验证权限、scope 和版本；Flag 已升级而任务仍携带旧共享字段时应阻止执行并要求重新创建，不静默放大影响范围。

## 8. 迁移阶段 A：兼容结构上线

此阶段不合并任何旧 Flag，不改变其评估行为。

1. **盘点与备份**：只读生成按项目、环境、Key 的清单，记录重复和孤立数据、Pending、未完成任务、实验及现有 ID。备份包含配置和相关历史，验证可恢复。
2. **扩展 schema**：新增定义、版本和任务存储；为环境记录增加 ProjectId、NormalizedKey 等字段，为 MongoDB Project 增加 FlagCatalogVersion。新增字段暂时可空，旧文档缺失 DefinitionId 按 Legacy 解释；不建立 Key 登记表。
3. **部署兼容版本**：升级 API、后台任务、MCP/导入写入入口、控制平面和必要的评估存储适配；项目创建入口仍关闭。禁止旧写入版本与已启用新模型的库混跑。
4. **回填**：通过 EnvId 解析 ProjectId，并按统一规则生成 NormalizedKey；保留原 Id、Key、业务字段、历史和发布版本，不调用 MarkAsUpdated 制造业务变更。每批使用来源 revision/CAS，发生并发变化则重试。兼容版本的新写入必须同时填充这些字段。
5. **建立约束并验证事务协议**：短暂封锁创建、复制、删除和转换入口，完成增量追赶、字段完整性检查及重复检查，再建立 4.3 的索引。核实所有命名空间写入入口都使用 4.4 协议后恢复写入；普通 targeting 编辑不需要项目锁。不存在 LegacyGroup 回填任务。
6. **对账与验收**：核对记录数、归属、引用、快照和评估结果；解决重复后才加严格约束。孤立数据进入错误报告，不推断归属或自动删除。
7. **逐项目启用**：开放新项目创建入口，观察发布任务、错误率和 SDK 同步。原 Flag 全部继续 Legacy。

首次启用前可关闭入口回退兼容版本。出现 Project Flag 后，旧版本二进制不再是安全回滚目标；停止新创建、保留兼容读写版本，并修复或补偿故障。

## 9. 迁移阶段 B：显式升级旧 Flag

### 9.1 Dry-run 计划

用户选择项目和一个 Key，工具扫描该 Key 在所有环境中的旧 Flag，生成可审阅计划，不直接写入。

| 差异 | 首版策略 |
| --- | --- |
| 名称／描述／Tags 不同 | 用户选择项目定义内容，不自动取最新环境覆盖 |
| 类型不同 | 阻止自动转换，保持 Legacy 或用户先统一业务定义 |
| variations 值相同但 Id 不同 | 显式生成 ID 映射；不单凭位置映射 |
| variations 不同或同值多项导致映射歧义 | 人工决策，首版不自动求并集 |
| 归档状态不同 | 首版阻止转换，先明确生命周期；不能把归档等同关闭 |
| 某环境缺少 Flag | 显式确认新增配置和返回值变化，否则保持 Legacy |
| 有 Pending、待审批／定时变更或运行实验 | 首版暂缓，待完成或由用户显式处理 |

相同 Key 只用于查找候选，不能证明是同一业务开关。跨环境分配不同不是冲突：保留各环境独立的 targeting、开关和百分比。

### 9.2 Variation 与历史

迁移映射至少包含 `(OldFlagId, OldVariationId) → NewVariationId`，更新当前配置的 TargetUsers、Rules、Fallthrough 和 DisabledVariationId。不修改规则顺序、分桶参数或用户键。

优先保留可复用的 variation Id，必要时建立显式映射。历史审计、历史 revision 和已结束实验保存原始快照，不批量重写。历史恢复到已升级 Flag 时必须解析映射、检查当前定义并重新验证；无法无歧义恢复则拒绝，不能恢复旧共享定义覆盖整个项目。

即使返回值相同，variation Id 改变仍可能影响 SDK 详细结果和分析归因；dry-run 必须披露。分析查询需要识别迁移映射。迁移首版排除运行中的实验，并对分桶和评估结果做等价验证。

### 9.3 执行与恢复

```text
FlagMigration {
    MigrationId, ProjectId, Key, PlanVersion
    SourceFlagIds, SourceRevisions, BeforeSnapshots
    TargetDefinitionId, VariationMappings
    MissingEnvironmentDecisions
    State: Planned | Locked | Prepared | Publishing | Completed | NeedsRepair
    PerEnvironmentStatus, Errors
}
```

1. 审核计划后开始短事务并取得项目级并发控制，检查无同 Key 项目定义，并重新检查所有来源版本、实验和任务状态；计划过期则重新生成。
2. 保存不可变迁移计划、来源快照、Provisioning 定义及定义版本、恢复任务。此事务对来源记录作 revision/CAS 校验并登记迁移写入屏障；所有 Flag 写入和实验／任务绑定入口需原子遵守屏障，不能只在事务外查询状态后写入。任一来源发生竞争则整个准备事务失败重试。
3. 同一事务内绑定来源 DefinitionId；保留已有环境 FlagId，只为已确认的缺失环境创建配置任务。该显式升级命令是允许把已列入计划的同 Key Legacy 转为项目配置的入口，普通项目创建仍拒绝同 Key Legacy。
4. 提交后释放项目数据库锁。Provisioning 定义本身会阻止新建同 Key Legacy 或第二份项目定义；原 committed 快照继续服务，迁移屏障只限制此 Flag 的写入，不阻塞项目其他 Flag。
5. 后台生成和发布候选快照，幂等记录各环境应用结果；管理读取显示 migrating 状态。若项目规模超过单事务处理限制，首版暂缓此转换，分批绑定需另行设计，不能直接绕开准备事务。
6. 验证全部环境和关联引用，记录 Completed、定义切换为 Active，并解除迁移写入屏障。

失败保留 NeedsRepair 状态和来源快照，不半途把缺失定义解释成 Legacy。恢复按 MigrationId 重试，不重新分配已分配的 Id。

若还未对外发布且未开放后续写入，可在项目事务控制下撤销准备状态和绑定；取消或隔离关联任务，确认不会再重放后才清除未生效定义，保留迁移审计。若任何环境已发布，回退应作为新版本补偿发布，不能倒退 CommittedVersion 或只恢复数据库。如果已发生用户新编辑，必须以当前状态生成反向迁移计划，不能用旧备份覆盖。

## 10. 用户可见行为

项目列表同时展示 Project Flag 和 Legacy 分组；明确标记“项目级”或“环境级（旧）”，展开 Legacy 组查看各环境实例。不得让用户误认为 Legacy 同名实例共享定义。

Project Flag 详情将“定义”和“环境配置”分开。编辑 variations 时列出影响环境，展示目标版本与应用进度；环境内仍可看到该环境实际生效的版本。

Legacy 详情维持原操作，提供“升级为项目级”入口及 dry-run 差异报告。升级不是普通保存动作，缺失环境、ID 映射、共享返回值等变化必须在计划里说明。

## 11. 验收清单

- 两种模型在同一项目可正常创建、读取和环境 targeting 编辑。
- 新入口不创建 Legacy；旧 API 例外行为与弃用信息明确。
- 同 Key 并发创建、Legacy/Project 跨表冲突、大小写冲突均被唯一索引和项目事务协议阻止；验证 PostgreSQL 等锁后重新查询和 MongoDB 写冲突后整笔事务重试。
- 导入、MCP、复制、旧 API 及后台任务不绕过同一并发协议；多实例测试不依赖进程内锁。项目锁不覆盖普通开关和 targeting 编辑，也不跨越外部发布。
- Test 权限不能修改生产共享定义；项目编辑不能绕过受保护环境审批。
- 同时创建环境与 Flag 不漏配；失败初始化不产生可用的半成品环境。
- 定义发布期间环境写入有明确冲突结果；任务重复、乱序和进程崩溃不覆盖新版本。
- SDK 完整快照、流式增量、数据库回源、Redis 重建和重连结果一致，Pending 不可见。
- PostgreSQL 和 MongoDB、控制平面开启／关闭、受支持缓存和 MQ 组合满足同一语义。
- 原有 FlagId、Trigger、历史、已结束实验关联有效；旧任务在转换后不会扩大作用域。
- 纯结构升级不改变评估结果；显式转换除已审阅的新增环境行为外，保持返回值、规则顺序和分桶结果。
- 缺失 Flag 与关闭 Flag 的差异有专门回归场景；variation ID 改变有分析归因与历史恢复场景。
- 回滚以新版本补偿和迁移重试经过演练；Deleted 定义阻止项目 Key 立即复用，Legacy Key 复用时旧消息／任务不能误命中新资源。

## 12. 建议交付顺序与待定项

交付顺序：兼容 schema、业务表索引和项目事务协议 → 双模型读写与权限 → 可靠发布及环境初始化 → 新 UI/API 项目创建 → 旧 Flag dry-run → 显式转换工具。上线新模型不依赖所有旧 Flag 完成转换。

实现前需确定的产品／部署参数：

1. 旧环境创建 API 的兼容期和关闭版本；本文默认有明确的过渡例外。
2. MongoDB 多文档事务部署条件及升级指引；本文不包含无事务部署替代实现。
3. 项目定义变更覆盖多环境审批的具体交互和审批合并规则。
4. 大项目发布的批大小、超时、告警阈值及后台重试策略。

以上不影响已确认的数据所有权和“旧 Flag 保持环境级、新入口创建项目级 Flag”的方向；未解决发布一致性与权限边界之前，不应开放新模型写入。

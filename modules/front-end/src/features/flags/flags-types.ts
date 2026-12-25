export type FlagVariationType =
  "boolean" | "string" | "number" | "json" | string

export type FlagUser = {
  id?: string
  name?: string
  email?: string
}

export type FlagLastChange = {
  operator?: FlagUser
  happenedAt: string
  comment?: string
}

export type FlagServingOverview = {
  disabledVariation?: string
  enabledVariations?: string[]
}

export type FeatureFlag = {
  id: string
  name: string
  key: string
  description?: string
  tags: string[]
  isEnabled: boolean
  createdAt: string
  updatedAt: string
  variationType: FlagVariationType
  serves?: FlagServingOverview
  creator?: FlagUser
  lastChange?: FlagLastChange
  envId?: string
  revision?: string
  isArchived?: boolean
  /** Missing on flags from older API versions; treat as enabled. */
  insightsEnabled?: boolean
  creatorId?: string
  updatorId?: string
  variations?: FlagVariation[]
  targetUsers?: FlagTargetUsers[]
  rules?: FlagRule[]
  fallthrough?: FlagFallthrough | null
  disabledVariationId?: string
  exptIncludeAllTargets?: boolean
}

export type FlagVariation = {
  id: string
  name: string
  value: string
}

export type FlagRuleVariation = {
  id: string
  rollout: [number, number]
}

export type FlagCondition = {
  id: string
  property: string
  op: string
  value: string
  type?: string
  multipleValue?: string[]
}

export type FlagRule = {
  id: string
  name: string
  conditions: FlagCondition[]
  variations: FlagRuleVariation[]
  dispatchKey?: string | null
}

export type FlagTargetUsers = {
  variationId: string
  keyIds: string[]
}

export type FlagFallthrough = {
  includedInExpt?: boolean
  variations: FlagRuleVariation[]
  dispatchKey?: string | null
  isNotPercentageRollout?: boolean
}

export type FlagTargeting = {
  disabledVariationId: string
  targetUsers: FlagTargetUsers[]
  rules: FlagRule[]
  fallthrough: FlagFallthrough
  exptIncludeAllTargets: boolean
}

export type RunningExperiment = {
  id: string
  name: string
}

export type PendingFlagChange = {
  id: string
  type: "Schedule" | "ChangeRequest"
  status:
    "PendingReview" | "PendingExecution" | "Applying" | "Approved" | "Declined" | "Applied"
  flagId: string
  creatorId: string
  creatorName: string
  createdAt: string
  dataChange: { previous?: string; current?: string }
  instructions: Array<{ kind: string; value: unknown }>
  scheduleTitle?: string
  scheduledTime?: string
  changeRequestId?: string
  changeRequestReason?: string
  reviewers?: Array<{
    memberId: string
    name?: string
    email?: string
    action: string
    timestamp?: string | null
  }>
}

export type PagedFeatureFlags = {
  items: FeatureFlag[]
  totalCount: number
}

export type UserPolicy = {
  name?: string
  type: string
  statements: Array<{
    resourceType: string
    effect: string
    actions: string[]
    resources: string[]
  }>
}

export type FlagListFilter = {
  name: string
  tags: string[]
  isEnabled?: boolean
  isArchived: boolean
  sortBy: "created_at" | "key"
  pageIndex: number
  pageSize: number
}

export type CopyPrecheckResult = {
  id: string
  keyCheck: boolean
  targetUserCheck: boolean
  targetRuleCheck: boolean
  newProperties: string[]
  passed: boolean
}

export type FlagCreationPayload = {
  name: string
  key: string
  description: string
  tags: string[]
  isEnabled: boolean
  variationType: "boolean" | "string" | "number" | "json"
  enabledVariationId: string
  disabledVariationId: string
  variations: Array<{ id: string; name: string; value: string }>
  insightsEnabled?: boolean
}

export type FlagComparisonVariation = {
  id: string
  name?: string
  value: string
}

export type FlagComparisonRule = {
  id?: string
  name?: string
  conditions?: Array<Record<string, unknown>>
  variations?: Array<Record<string, unknown>>
  [key: string]: unknown
}

export type FlagComparisonTargetUsers = {
  variationId: string
  keyIds: string[]
}

export type FlagComparisonFallthrough = {
  variations?: Array<Record<string, unknown>>
  [key: string]: unknown
}

export type FlagComparisonValue = {
  id: string
  name: string
  key: string
  isEnabled: boolean
  variations: FlagComparisonVariation[]
  targetUsers: FlagComparisonTargetUsers[]
  rules: FlagComparisonRule[]
  fallthrough: FlagComparisonFallthrough | null
  disabledVariationId: string
}

export type FlagComparisonDetail = {
  source: FlagComparisonValue
  target: FlagComparisonValue
  diff: {
    onOffState: {
      source: boolean
      target: boolean
      isDifferent: boolean
    }
    individualTargeting: Array<{ isDifferent: boolean }>
    targetingRule: Array<{
      source: FlagComparisonRule | null
      target: FlagComparisonRule | null
      isDifferent: boolean
      isOrderDifferent?: boolean
      canAppend?: boolean
    }>
    defaultRule: { isDifferent: boolean }
    offVariation: { isDifferent: boolean }
  }
  relatedSegments: Array<{ key: string; value: string }>
  isRulesCopyable: boolean
}

export type FlagSettingCopyMode = "append" | "overwrite"

export type FlagSettingCopyOptions = {
  onOffState: boolean
  individualTargeting: {
    copy: boolean
    mode: FlagSettingCopyMode
  }
  targetingRule: {
    copy: boolean
    mode: FlagSettingCopyMode
  }
  defaultRule: boolean
  offVariation: boolean
}

// ---- Generic ----
export interface PagedResult<T> {
  page: number
  pageSize: number
  totalPages: number
  totalItems: number
  items: T[]
}

// ---- Illustrations ----
export interface IllustrationTagDto {
  id: string
  name: string
  category?: string
  source?: string
  confidence?: number
  displayNamesJson?: string
}

export interface IllustrationExternalSourceDto {
  id: string
  platform: string
  externalId: string
  pageIndex?: number
  sourceUrl?: string
  originalTitle?: string
  originalCaption?: string
  publishedAt?: string
  xRestrict?: number
  syncStatus: string
  syncedAt?: string
}

export interface IllustrationRelatedPageDto {
  illustrationId: string
  mainFileId?: string
  title?: string
  pageIndex?: number
  fileName?: string
  isCurrent: boolean
}

export interface IllustrationAuthorDto {
  id: string
  name: string
  avatarPath?: string
}

export interface IllustrationFileSummaryDto {
  id: string
  rootName?: string
  filePath: string
  fileName: string
  thumbnailPath?: string
  width: number
  height: number
  aspectRatio?: number
  fileSizeBytes: number
  fileExtension: string
  isMissing: boolean
}

export interface IllustrationListItemDto {
  id: string
  title?: string
  description?: string
  createdAt: string
  updatedAt: string
  deletedAt?: string
  isFavorite: boolean
  rating?: string
  autoTaggedAt?: string
  mainFile?: IllustrationFileSummaryDto
  tags: IllustrationTagDto[]
  authors: IllustrationAuthorDto[]
}

export interface IllustrationDetailDto {
  id: string
  title?: string
  description?: string
  createdAt: string
  updatedAt: string
  isFavorite: boolean
  rating?: string
  autoTaggedAt?: string
  isDeleted: boolean
  deletedAt?: string
  deletedBy?: string
  mainFile?: IllustrationFileSummaryDto
  files: IllustrationFileSummaryDto[]
  tags: IllustrationTagDto[]
  authors: IllustrationAuthorDto[]
  externalSources?: IllustrationExternalSourceDto[]
  relatedPages?: IllustrationRelatedPageDto[]
}

export interface IllustrationQueryParams {
  page?: number
  pageSize?: number
  sortBy?: string
  sortDirection?: string
  search?: string
  tagIds?: string[]
  tagNames?: string[]
  tagMatchMode?: 'all' | 'any'
  tagSource?: 'ai' | 'pixiv' | 'manual'
  excludeTagIds?: string[]
  category?: string
  isFavorite?: boolean
  authorIds?: string[]
  authorNames?: string[]
  source?: string
  hasMissingFiles?: boolean
  hasDuplicates?: boolean
  untagged?: boolean
  unattributed?: boolean
  rating?: string
  excludeExplicit?: boolean
  autoTagged?: boolean
  pixivSyncStatus?: string
  orientation?: 'landscape' | 'portrait' | 'square'
  minLongEdge?: number
  maxLongEdge?: number
  minWidth?: number
  minHeight?: number
  extensions?: string[]
  hasMultipleFiles?: boolean
  includeDeleted?: boolean
  fromYear?: number
  fromMonth?: number
  cursorYear?: number
  cursorMonth?: number
  takeMonths?: number
  direction?: 'older' | 'newer'
  cursorCreatedAt?: string
  cursorId?: string
  limit?: number
}

export interface UpdateIllustrationRequest {
  title?: string
  description?: string
  isFavorite?: boolean
}

export type BulkIllustrationAction =
  | 'favorite'
  | 'unfavorite'
  | 'add-tags'
  | 'remove-tags'
  | 'add-authors'
  | 'remove-authors'
  | 'trash'
  | 'restore'

export interface BulkIllustrationRequest {
  illustrationIds: string[]
  action: BulkIllustrationAction
  tagIds?: string[]
  authorIds?: string[]
}

export interface BulkIllustrationResult {
  requested: number
  affected: number
  notFound: number
}

export interface HardDeleteIllustrationSummaryDto {
  deletedIllustrations: number
  skippedActive: number
  notFound: number
  deletedThumbnails: number
  physicalFilesDeleted: number
  physicalFilesSkippedReadOnly: number
  physicalFilesFailed: number
}

export interface BulkHardDeleteRequest {
  illustrationIds: string[]
  deletePhysicalFiles: boolean
}

export interface AddTagRequest {
  tagId: string
}

export interface AddAuthorRequest {
  authorId: string
}

// ---- Timeline ----
export interface IllustrationTimelineItemDto {
  id: string
  isFavorite: boolean
  createdAt?: string
  totalTagCount?: number
  mainFile?: IllustrationTimelineFileDto
  tags: IllustrationTimelineTagDto[]
}

export interface IllustrationTimelineFileDto {
  id: string
  width: number
  height: number
  aspectRatio?: number
}

export interface IllustrationTimelineTagDto {
  id: string
  name: string
  category?: string
  source?: string
  confidence?: number
  displayNamesJson?: string
}

export interface IllustrationTimelineDayDto {
  day: string
  list: IllustrationTimelineItemDto[]
}

export interface IllustrationTimelineExtraDayInfoDto {
  count: number
  year: number
  month: number
  m: string
}

export interface IllustrationTimelineExtraDto {
  days: Record<string, IllustrationTimelineExtraDayInfoDto>
}

export interface IllustrationTimelineDuplicateFilesDto {
  duplicateFiles: Record<string, string[]>
}

export interface IllustrationTimelineResultDto {
  result: IllustrationTimelineDayDto[]
  extra: IllustrationTimelineExtraDto
  duplicateFiles: IllustrationTimelineDuplicateFilesDto
}

export interface IllustrationTimelineWindowDto {
  months: IllustrationTimelineWindowMonthDto[]
  result: IllustrationTimelineDayDto[]
  extra: IllustrationTimelineExtraDto
  duplicateFiles: IllustrationTimelineDuplicateFilesDto
  nextCursorYear?: number
  nextCursorMonth?: number
  hasMore: boolean
  hasOlder?: boolean
  olderCursorCreatedAt?: string
  olderCursorId?: string
  hasNewer?: boolean
  newerCursorCreatedAt?: string
  newerCursorId?: string
}

export interface IllustrationTimelineWindowMonthDto {
  year: number
  month: number
  count: number
}

export interface IllustrationTimelineIndexDto {
  totalItems: number
  years: IllustrationTimelineYearIndexDto[]
  memories: IllustrationTimelineMemoryDto[]
}

export interface IllustrationTimelineYearIndexDto {
  year: number
  count: number
  coverFileId?: string
  months: IllustrationTimelineMonthIndexDto[]
}

export interface IllustrationTimelineMonthIndexDto {
  month: number
  count: number
  coverFileId?: string
}

export interface IllustrationTimelineMemoryDto {
  label: string
  year: number
  date: string
  count: number
  coverFileIds: string[]
}

// ---- Tags ----
export interface TagListItemDto {
  id: string
  name: string
  category?: string
  displayNamesJson?: string
  usageCount: number
  aiUsageCount: number
  pixivUsageCount: number
  manualUsageCount: number
}

export interface TagQueryParams {
  page?: number
  pageSize?: number
  search?: string
  category?: string
  source?: 'ai' | 'pixiv' | 'manual'
  untranslatedOnly?: boolean
  sortBy?: string
  sortDirection?: string
}

export interface CreateTagRequest {
  name: string
  category?: string
  displayNamesJson?: string | null
}

export interface UpdateTagRequest {
  name?: string
  category?: string
  displayNamesJson?: string | null
}

export interface TagGlossaryFileDto {
  fileName: string
  defaultLocale: string
  sizeBytes: number
  entryCount: number
  updatedAt: string
}

export interface TagGlossaryStatusDto {
  directory: string
  totalLoadedEntries: number
  totalTags: number
  translatedTags: number
  untranslatedTags: number
  files: TagGlossaryFileDto[]
}

export interface TagGlossaryApplyRequest {
  overwriteExisting?: boolean
  overwriteManual?: boolean
}

export interface TagGlossaryApplyResultDto {
  filesLoaded: number
  dictionaryEntries: number
  totalTagsScanned: number
  tagsUpdated: number
  tagsSkippedManual: number
  tagsUnchanged: number
}

// ---- Authors ----
export interface AuthorExternalAccountDto {
  platform: string
  externalUserId: string
  externalAccount?: string
  displayName?: string
  profileUrl?: string
  syncedAt?: string
}

export interface AuthorListItemDto {
  id: string
  name: string
  description?: string
  avatarPath?: string
  createdAt: string
  updatedAt: string
  illustrationCount: number
  externalAccounts?: AuthorExternalAccountDto[]
}

export interface AuthorDetailDto {
  id: string
  name: string
  description?: string
  avatarPath?: string
  createdAt: string
  updatedAt: string
  illustrationCount: number
  externalAccounts?: AuthorExternalAccountDto[]
}

export interface AuthorQueryParams {
  page?: number
  pageSize?: number
  search?: string
  sortBy?: string
  sortDirection?: string
}

export interface CreateAuthorRequest {
  name: string
  description?: string
  avatarPath?: string
}

export interface UpdateAuthorRequest {
  name?: string
  description?: string
  avatarPath?: string
}

// ---- Duplicates ----
export interface DuplicateIllustrationDto {
  fileId: string
  illustrationId: string
  title?: string
  fileName: string
  filePath: string
  fileSizeBytes: number
  width: number
  height: number
  thumbnailPath?: string
  lastModified: string
  isMissing: boolean
  source?: string
}

export interface DuplicateGroupDto {
  checksum: string
  count: number
  totalSizeBytes: number
  files: DuplicateIllustrationDto[]
}

export interface DuplicatePageResponseDto {
  page: number
  pageSize: number
  totalPages: number
  totalGroups: number
  totalRedundantFiles: number
  totalReclaimableBytes: number
  lastScannedAt?: string | null
  isScanning: boolean
  items: DuplicateGroupDto[]
}

export interface DuplicateScanResultDto {
  groupsFound: number
  redundantFiles: number
  reclaimableBytes: number
  scannedAt: string
}

export type DuplicateKeepStrategy =
  | 'earliest'
  | 'latest'
  | 'shortest-path'
  | 'longest-path'
  | 'keep-file'

export interface ResolveDuplicatesRequest {
  strategy: DuplicateKeepStrategy
  checksums?: string[]
  keepFileId?: string
  preferredPathPrefix?: string
  deletePhysicalFiles?: boolean
}

export interface ResolveDuplicatesResultDto {
  groupsProcessed: number
  filesRemoved: number
  physicalFilesDeleted: number
  physicalFilesFailed: number
  emptyIllustrationsTrashed: number
  reclaimedBytes: number
}

// ---- Stats ----
export interface BasicCountsDto {
  totalIllustrations: number
  activeIllustrations: number
  totalFiles: number
  favoriteCount: number
  deletedCount: number
  missingFileCount: number
  untaggedCount: number
  unattributedCount: number
  duplicateGroupCount: number
  duplicateFileCount: number
}

export interface TagUsageDto {
  id: string
  name: string
  category?: string
  displayNamesJson?: string
  usageCount: number
  aiUsageCount: number
  pixivUsageCount: number
  manualUsageCount: number
}

export interface AuthorUsageDto {
  id: string
  name: string
  illustrationCount: number
}

export interface FileExtensionStatDto {
  extension: string
  count: number
  totalSizeBytes: number
}

export interface TagCategoryCountDto {
  category?: string
  count: number
}

export interface FileStatsDto {
  byExtension: FileExtensionStatDto[]
  averageWidth?: number
  averageHeight?: number
}

export interface StatsDto {
  basicCounts: BasicCountsDto
  topTags: TagUsageDto[]
  topTagsBySource?: Record<string, TagUsageDto[]>
  tagCategoryCounts: TagCategoryCountDto[]
  topAuthors: AuthorUsageDto[]
  fileStats: FileStatsDto
}

// ---- Storage ----
export interface StorageRootStatDto {
  id?: string | null
  name: string
  displayName?: string
  rootDirectory: string
  fileCount: number
  missingFileCount: number
  isConfigured: boolean
  isOnline?: boolean
  isReadOnly?: boolean
  sentinelFile?: string | null
  autoTagOnImport?: boolean
  autoPixivSyncOnImport?: boolean
}

export interface MediaDirectoryEntryDto {
  name: string
  relativePath: string
  fullPath: string
  isUsedByRoot: boolean
  usedByRootName?: string | null
}

export interface MediaBrowseResultDto {
  mediaRootConfigured: boolean
  mediaRootPath?: string | null
  currentPath: string
  parentPath?: string | null
  entries: MediaDirectoryEntryDto[]
}

export interface CreateStorageRootRequest {
  name: string
  displayName: string
  relativePath: string
  readOnly: boolean
  sentinelFile?: string | null
  autoTagOnImport: boolean
  autoPixivSyncOnImport: boolean
}

export interface UpdateStorageRootRequest {
  displayName: string
  readOnly: boolean
  sentinelFile?: string | null
  autoTagOnImport: boolean
  autoPixivSyncOnImport: boolean
}

export interface DeleteStorageRootResultDto {
  name: string
  purgedIllustrations: number
  purgedFiles: number
  deletedThumbnails: number
}

export interface ScanMissingResultDto {
  totalScanned: number
  newlyMissing: number
  newlyFound: number
}

export interface BrowseEntryDto {
  name: string
  relativePath: string
  isDirectory: boolean
  hasIllustration: boolean
  fileSizeBytes?: number
}

export interface BrowseResultDto {
  rootName: string
  path: string
  entries: BrowseEntryDto[]
}

// ---- Import ----
export type ImportJobStatus = 'Pending' | 'Running' | 'Completed' | 'Failed'

export interface ImportFileError {
  filePath: string
  reason: string
}

export interface ImportResult {
  newIllustrations: number
  newFiles: number
  updatedFiles: number
  skippedExisting: number
  failedFiles?: number
  autoTagQueuedCount?: number
  autoPixivSyncQueuedCount?: number
  errors?: ImportFileError[]
}

export interface ImportJob {
  id: string
  status: ImportJobStatus
  queuedAt: string
  startedAt?: string
  completedAt?: string
  error?: string
  result?: ImportResult
}

// ---- Persistent Background Jobs ----
export type BackgroundJobType = 'import' | 'missing-scan' | 'duplicate-scan' | 'pixai-tag' | 'pixiv-sync'

export type BackgroundJobStatus =
  | 'queued'
  | 'running'
  | 'completed'
  | 'completed_with_errors'
  | 'failed'
  | 'cancelled'

export interface BackgroundJobErrorSample {
  itemKey: string
  reason: string
}

export interface BackgroundJobDto {
  id: string
  jobType: BackgroundJobType | string
  status: BackgroundJobStatus
  payloadJson?: string
  totalItems: number
  processedItems: number
  succeededItems: number
  failedItems: number
  skippedItems: number
  currentItemLabel?: string
  resultSummaryJson?: string
  errorMessage?: string
  errorSamples: BackgroundJobErrorSample[]
  queuedAt: string
  startedAt?: string
  completedAt?: string
  updatedAt: string
}

// ---- Auto-Tagging ----
export interface AutoTaggerNodeStatusDto {
  baseUrl: string
  isPrimary: boolean
  isReady: boolean
  reason?: string | null
  modelVersion?: string | null
  executionProvider: string
  latencyMs?: number | null
}

export interface AutoTaggingStatusDto {
  enabled: boolean
  providerName: string
  modelVersion: string
  isReady: boolean
  reason?: string
  modelPath?: string
  executionProvider: string
  maxTagsPerIllustration: number
  categoryThresholds: Record<string, number>
  activeIllustrations: number
  pendingAutoTagCount: number
  untaggedCount: number
  nodes?: AutoTaggerNodeStatusDto[]
  externalLlmEnabled: boolean
  externalLlmProtocol: string
  externalLlmBaseUrl?: string
  externalLlmModel?: string
}

export interface RunAutoTaggingJobRequest {
  provider?: string
  illustrationIds?: string[]
  forceRetag?: boolean
  retryFailed?: boolean
  onlyUntagged?: boolean
  maxItems?: number
  maxTagsPerIllustration?: number
  categoryThresholds?: Record<string, number>
  initializationRunId?: string | null
}

export interface AutoTaggingFileError {
  illustrationId: string
  filePath: string
  reason: string
}

export interface AutoTaggingJobResultDto {
  providerName: string
  modelVersion: string
  totalCandidates: number
  processedIllustrations: number
  taggedIllustrations: number
  skippedIllustrations: number
  failedIllustrations: number
  newTagsCreated: number
  tagLinksAdded: number
  tagLinksUpdated: number
  errors: AutoTaggingFileError[]
}

// ---- Pixiv Sync ----
export interface PixivStatusDto {
  enabled: boolean
  isConfigured: boolean
  tokenSource: string
  accountUserId?: string
  accountUserName?: string
  proxyConfigured: boolean
  acceptLanguage: string
  downloadAuthorAvatars: boolean
  syncTags: boolean
  activeIllustrations: number
  syncedCount: number
  pendingOrUnsyncedCount: number
  deletedOnSourceCount: number
  notMatchedCount: number
  failedCount: number
}

export interface RunPixivSyncJobRequest {
  illustrationIds?: string[]
  maxItems?: number
  forceResync?: boolean
  retryFailed?: boolean
  includeDeletedOnSource?: boolean
  includeNotMatched?: boolean
  downloadAuthorAvatars?: boolean
  initializationRunId?: string | null
}

export interface PixivSyncItemError {
  illustrationId: string
  itemKey: string
  reason: string
}

export interface PixivSyncJobResultDto {
  totalCandidateIllustrations: number
  uniquePidsRequested: number
  processedIllustrations: number
  syncedIllustrations: number
  deletedOnSourceIllustrations: number
  notMatchedIllustrations: number
  skippedIllustrations: number
  failedIllustrations: number
  authorsCreated: number
  authorsLinked: number
  avatarsDownloaded: number
  newTagsCreated: number
  tagLinksAdded: number
  stoppedEarlyReason?: string
  errors: PixivSyncItemError[]
}

export interface PixivOAuthStartResponseDto {
  loginUrl: string
  state: string
}

export interface PixivAuthResultDto {
  success: boolean
  refreshToken?: string
  userId?: string
  userName?: string
  persistedToStore: boolean
  message?: string
}

export interface BindPixivRequest {
  pidOrUrl: string
  pageIndex?: number
  syncNow?: boolean
}

export interface BindPixivResultDto {
  illustration: IllustrationDetailDto
  synced: boolean
  syncStatus: string
  message?: string
}

// ---- Settings ----
export interface AutomationSettingsDto {
  autoImportEnabled: boolean
  importIntervalMinutes: number
  initialDelaySeconds: number
}

export interface StorageRootAutomationSettingDto {
  name: string
  rootDirectory: string
  isOnline: boolean
  isReadOnly: boolean
  autoTagOnImport: boolean
  autoPixivSyncOnImport: boolean
}

export interface UpdateStorageRootPolicyItem {
  name: string
  autoTagOnImport: boolean
  autoPixivSyncOnImport: boolean
}

export interface ExternalLlmSettingsDto {
  enabled: boolean
  protocol: string
  baseUrl: string
  model: string
  timeoutSeconds: number
}

export interface HttpTaggerSettingsDto {
  baseUrl: string
  additionalEndpoints: string[]
  timeoutSeconds: number
  concurrencyPerNode: number
  batchSize: number
  preResizeBeforeUpload: boolean
  preResizeMaxEdge: number
}

export interface AutoTaggingSettingsDto {
  enabled: boolean
  defaultProvider: string
  maxTagsPerIllustration: number
  unloadAfterJob: boolean
  categoryThresholds: Record<string, number>
  httpTagger?: HttpTaggerSettingsDto
  externalLlm: ExternalLlmSettingsDto
}

export interface PixivSettingsDto {
  enabled: boolean
  proxyUrl?: string | null
  acceptLanguage: string
  minDelayMs: number
  maxDelayMs: number
  maxRetriesOnRateLimit: number
  maxConsecutiveFailures: number
  downloadAuthorAvatars: boolean
  syncTags: boolean
  customFilenamePatterns: string[]
}

export interface SystemDiagnosticsDto {
  appVersion: string
  dotNetVersion: string
  osDescription: string
  environmentName: string
  mediaRoot?: string
  dataRoot?: string
  thumbnailRoot: string
  glossaryDirectory: string
  autoTaggingProvider: string
  autoTaggingReady: boolean
  autoTaggingModelVersion: string
  autoTaggingExecutionProvider: string
  activeIllustrations: number
  totalTags: number
  totalAuthors: number
  totalFiles: number
  activeJobCount: number
}

export interface RuntimeSettingsDto {
  automation: AutomationSettingsDto
  storageRoots: StorageRootAutomationSettingDto[]
  autoTagging: AutoTaggingSettingsDto
  pixiv: PixivSettingsDto
  system: SystemDiagnosticsDto
}

export interface UpdateRuntimeSettingsRequest {
  automation?: AutomationSettingsDto
  storageRoots?: UpdateStorageRootPolicyItem[]
  autoTagging?: AutoTaggingSettingsDto
  pixiv?: PixivSettingsDto
}

export interface TestPixivPatternRequest {
  sampleFilePath: string
  customPatterns?: string[]
}

export interface TestPixivPatternResultDto {
  matched: boolean
  pid?: string
  pageIndex?: number
  matchedRule?: string
  error?: string
}

// ---- Library Initialization Pipeline ----
export type InitializationRunStatus =
  | 'importing'
  | 'preparing'
  | 'running'
  | 'paused'
  | 'completed'
  | 'cancelled'

export type InitializationTrack = 'onnx' | 'pixiv'
export type InitializationItemStatus = 'pending' | 'succeeded' | 'failed' | 'skipped'

export interface InitializationTrackProgressDto {
  enabled: boolean
  total: number
  filteredOut: number
  pending: number
  succeeded: number
  failed: number
  skipped: number
  activeJobId?: string | null
  lastRunAt?: string | null
  nextRunAt?: string | null
  pausedReason?: string | null
}

export interface InitializationRunDto {
  id: string
  status: InitializationRunStatus
  timeZoneId: string
  targetRoots?: string[] | null
  runImport: boolean
  importJobId?: string | null
  importJobStatus?: BackgroundJobStatus | string | null
  importCompleted: boolean
  precheckCompleted: boolean
  enableAutoTag: boolean
  autoTagBatchSize: number
  autoTagIntervalMinutes: number
  autoTagWindowStartHour?: number | null
  autoTagWindowEndHour?: number | null
  isInAutoTagWindow: boolean
  enablePixivSync: boolean
  pixivBatchSize: number
  pixivIntervalMinutes: number
  pixivDailyQuota: number
  pixivCooldownHours: number
  pixivDownloadAuthorAvatars: boolean
  pixivQuotaDate?: string | null
  pixivQuotaUsedToday: number
  pixivCooldownUntil?: string | null
  enableDailyAutomationOnComplete: boolean
  pauseReason?: string | null
  autoTag: InitializationTrackProgressDto
  pixiv: InitializationTrackProgressDto
  createdAt: string
  startedAt?: string | null
  completedAt?: string | null
  updatedAt: string
}

export interface InitializationItemDto {
  id: string
  illustrationId: string
  track: InitializationTrack
  status: InitializationItemStatus
  externalId?: string | null
  pageIndex?: number | null
  fileLabel?: string | null
  errorMessage?: string | null
  attemptCount: number
  createdAt: string
  processedAt?: string | null
}

export interface InitializationOverviewDto {
  activeRun?: InitializationRunDto | null
  latestRun?: InitializationRunDto | null
  hasActiveRun: boolean
  blocksManualImport: boolean
  blocksMissingScan: boolean
  gateMessage?: string | null
}

export interface StartInitializationRunRequest {
  timeZoneId?: string
  targetRoots?: string[] | null
  runImport: boolean
  enableAutoTag: boolean
  autoTagBatchSize: number
  autoTagIntervalMinutes: number
  autoTagWindowStartHour?: number | null
  autoTagWindowEndHour?: number | null
  enablePixivSync: boolean
  pixivBatchSize: number
  pixivIntervalMinutes: number
  pixivDailyQuota: number
  pixivCooldownHours: number
  pixivDownloadAuthorAvatars: boolean
  enableDailyAutomationOnComplete: boolean
}

export interface RetryInitializationFailedRequest {
  track: 'onnx' | 'pixiv' | 'all'
}

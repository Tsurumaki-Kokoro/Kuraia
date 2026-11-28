<template>
  <div class="flat-page">
    <PageHeader
      :title="t('import.title')"
      :eyebrow="t('import.eyebrow')"
      :description="t('import.description')"
    >
      <template #actions>
        <UButton
          :label="t('import.scanMissing')"
          icon="i-heroicons-magnifying-glass"
          color="neutral"
          variant="outline"
          :loading="startingMissingScan"
          :disabled="hasActiveMissingScan"
          @click="startJob('missing-scan')"
        />
        <UButton
          :label="t('import.runImport')"
          icon="i-heroicons-arrow-up-tray"
          color="primary"
          :loading="startingImport"
          :disabled="hasActiveImport"
          @click="startJob('import')"
        />
      </template>
    </PageHeader>

    <Panel
      :title="t('import.autoTagTitle')"
      :eyebrow="t('import.autoTagEyebrow')"
      :description="t('import.autoTagDesc')"
    >
      <template #actions>
        <div class="flex items-center gap-2">
          <UBadge
            v-if="taggingStatus"
            :label="taggingStatus.isReady ? t('import.modelReady') : t('import.modelNotReady')"
            :color="taggingStatus.isReady ? 'success' : 'warning'"
            variant="soft"
          />
          <UButton
            to="/settings?tab=tagging"
            :label="t('import.taggingSettingsBtn')"
            icon="i-heroicons-cog-6-tooth"
            color="neutral"
            variant="ghost"
            size="sm"
          />
          <UButton
            :label="t('import.runAutoTag')"
            icon="i-heroicons-sparkles"
            color="primary"
            :loading="startingAutoTag"
            :disabled="!taggingStatus?.isReady || hasActivePixaiTag"
            @click="startAutoTagJob"
          />
        </div>
      </template>

      <div v-if="loadingTaggingStatus && !taggingStatus" class="grid gap-3 md:grid-cols-4">
        <USkeleton v-for="n in 4" :key="n" class="h-20 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="taggingStatusError && !taggingStatus"
        icon="i-heroicons-exclamation-triangle"
        :title="t('settings.failedTitle')"
        :description="t('settings.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" size="sm" @click="loadTaggingStatus" />
        </template>
      </EmptyState>

      <div v-else-if="taggingStatus" class="space-y-4">
        <div class="grid gap-3 md:grid-cols-4">
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.providerLabel') }}</p>
            <p class="mt-1 font-mono text-sm font-semibold" style="color: var(--app-ink);">
              {{ taggingStatus.providerName }} ({{ taggingStatus.modelVersion }})
            </p>
            <p class="mt-0.5 text-[11px]" style="color: var(--app-muted);">{{ taggingStatus.executionProvider }}</p>
          </div>
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.pendingAutoTag') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ taggingStatus.pendingAutoTagCount.toLocaleString() }}
            </p>
          </div>
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.untaggedLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ taggingStatus.untaggedCount.toLocaleString() }}
            </p>
          </div>
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.externalLlmLabel') }}</p>
            <p class="mt-1 text-sm font-medium" style="color: var(--app-ink-2);">
              {{ taggingStatus.externalLlmEnabled ? `${taggingStatus.externalLlmProtocol} (${taggingStatus.externalLlmModel || '-'})` : t('import.externalLlmReserved') }}
            </p>
          </div>
        </div>

        <UAlert
          v-if="!taggingStatus.isReady && taggingStatus.reason"
          :title="t('import.modelNotReady')"
          :description="taggingStatus.reason"
          color="warning"
          variant="soft"
        />

        <div class="grid gap-3 md:grid-cols-4">
          <UFormField :label="t('import.batchLimitLabel')">
            <UInput v-model="autoTagForm.maxItemsInput" type="number" min="1" :placeholder="t('import.batchLimitPlaceholder')" />
          </UFormField>
          <UFormField :label="t('import.generalThreshold')">
            <UInput v-model="autoTagForm.generalThreshold" type="number" min="0.05" max="0.95" step="0.05" />
          </UFormField>
          <UFormField :label="t('import.characterThreshold')">
            <UInput v-model="autoTagForm.characterThreshold" type="number" min="0.05" max="0.95" step="0.05" />
          </UFormField>
          <div class="flex flex-col justify-end gap-1.5">
            <label class="flex cursor-pointer items-center gap-2 text-xs" style="color: var(--app-ink-2);">
              <input v-model="autoTagForm.onlyUntagged" type="checkbox" class="rounded">
              <span>{{ t('import.onlyUntaggedOption') }}</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2 text-xs" style="color: var(--app-ink-2);">
              <input v-model="autoTagForm.forceRetag" type="checkbox" class="rounded">
              <span>{{ t('import.forceRetagOption') }}</span>
            </label>
          </div>
        </div>
      </div>
    </Panel>

    <Panel
      :title="t('import.pixivTitle')"
      :eyebrow="t('import.pixivEyebrow')"
      :description="t('import.pixivDesc')"
    >
      <template #actions>
        <div class="flex flex-wrap items-center gap-2">
          <UBadge
            v-if="pixivStatus"
            :label="pixivStatus.isConfigured ? t('import.pixivConfigured') : t('import.pixivNotConfigured')"
            :color="pixivStatus.isConfigured ? 'success' : 'warning'"
            variant="soft"
          />
          <UButton
            to="/settings?tab=pixiv"
            :label="t('import.pixivConfigureBtn')"
            icon="i-heroicons-key"
            color="neutral"
            variant="outline"
          />
          <UButton
            :label="t('import.runPixivSync')"
            icon="i-heroicons-cloud-arrow-down"
            color="primary"
            :loading="startingPixivSync"
            :disabled="!pixivStatus?.isConfigured || hasActivePixivSync"
            @click="startPixivSyncJob"
          />
        </div>
      </template>

      <div v-if="loadingPixivStatus && !pixivStatus" class="grid gap-3 md:grid-cols-4">
        <USkeleton v-for="n in 4" :key="n" class="h-20 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="pixivStatusError && !pixivStatus"
        icon="i-heroicons-exclamation-triangle"
        :title="t('settings.failedTitle')"
        :description="t('settings.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" size="sm" @click="loadPixivStatus" />
        </template>
      </EmptyState>

      <div v-else-if="pixivStatus" class="space-y-4">
        <div class="grid gap-3 md:grid-cols-4">
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.pixivAccountLabel') }}</p>
            <p class="mt-1 truncate text-sm font-semibold" style="color: var(--app-ink);">
              {{ pixivStatus.accountUserName || (pixivStatus.isConfigured ? pixivStatus.tokenSource : t('import.pixivNoAccount')) }}
            </p>
            <p class="mt-0.5 text-[11px]" style="color: var(--app-muted);">
              {{ pixivStatus.proxyConfigured ? t('import.pixivProxyOn') : t('import.pixivProxyOff') }} · {{ pixivStatus.acceptLanguage }}
            </p>
          </div>
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.pixivPendingLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ pixivStatus.pendingOrUnsyncedCount.toLocaleString() }}
            </p>
          </div>
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.pixivSyncedLabel') }}</p>
            <p class="mt-1 font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ pixivStatus.syncedCount.toLocaleString() }}
            </p>
          </div>
          <div class="surface-inset px-4 py-3">
            <p class="section-label">{{ t('import.pixivSkippedLabel') }}</p>
            <p class="mt-1 font-mono text-sm font-semibold tabular-nums" style="color: var(--app-ink);">
              {{ pixivStatus.deletedOnSourceCount.toLocaleString() }} / {{ pixivStatus.notMatchedCount.toLocaleString() }}
            </p>
            <p class="mt-0.5 text-[11px]" style="color: var(--app-muted);">{{ t('import.pixivDeletedVsUnmatched') }}</p>
          </div>
        </div>

        <UAlert
          v-if="!pixivStatus.isConfigured"
          :title="t('import.pixivNotConfigured')"
          :description="t('import.pixivNeedAuthHint')"
          color="warning"
          variant="soft"
        />

        <div class="grid gap-3 md:grid-cols-3">
          <UFormField :label="t('import.batchLimitLabel')">
            <UInput v-model="pixivForm.maxItemsInput" type="number" min="1" :placeholder="t('import.batchLimitPlaceholder')" />
          </UFormField>
          <div class="flex flex-col justify-end gap-1.5 md:col-span-2">
            <label class="flex cursor-pointer items-center gap-2 text-xs" style="color: var(--app-ink-2);">
              <input v-model="pixivForm.forceResync" type="checkbox" class="rounded">
              <span>{{ t('import.pixivForceResyncOption') }}</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2 text-xs" style="color: var(--app-ink-2);">
              <input v-model="pixivForm.retryFailed" type="checkbox" class="rounded">
              <span>{{ t('import.pixivRetryFailedOption') }}</span>
            </label>
            <label class="flex cursor-pointer items-center gap-2 text-xs" style="color: var(--app-ink-2);">
              <input v-model="pixivForm.downloadAuthorAvatars" type="checkbox" class="rounded">
              <span>{{ t('import.pixivDownloadAvatarsOption') }}</span>
            </label>
          </div>
        </div>
      </div>
    </Panel>

    <div class="grid gap-4 xl:grid-cols-[0.95fr_1.05fr]">
      <Panel
        :title="t('import.statusTitle')"
        :eyebrow="t('import.statusEyebrow')"
        :description="t('import.statusDesc')"
      >
        <template v-if="selectedJob && isJobActive(selectedJob.status)" #actions>
          <UButton
            :label="t('import.cancelJob')"
            icon="i-heroicons-stop"
            color="error"
            variant="soft"
            size="xs"
            :loading="cancelling"
            @click="cancelSelectedJob"
          />
        </template>

        <div class="space-y-4">
          <div class="surface-inset p-4">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <div>
                <p class="section-label mb-1.5">{{ t('import.currentState') }}</p>
                <div class="flex items-center gap-2">
                  <UBadge :label="jobStatusLabel" :color="statusColor" variant="soft" />
                  <UBadge v-if="selectedJob" :label="jobTypeLabel(selectedJob.jobType)" color="neutral" variant="outline" />
                </div>
              </div>
              <span v-if="selectedJob && selectedJob.totalItems > 0" class="font-mono text-sm font-semibold tabular-nums" style="color: var(--app-ink);">
                {{ selectedJob.processedItems }} / {{ selectedJob.totalItems }} ({{ progressPercent }}%)
              </span>
            </div>

            <div v-if="selectedJob && (selectedJob.totalItems > 0 || isJobActive(selectedJob.status))" class="mt-3 space-y-1.5">
              <div class="h-2 w-full overflow-hidden rounded-full" style="background: var(--app-border);">
                <div
                  class="h-full rounded-full transition-all duration-300"
                  :class="selectedJob.status === 'running' && !selectedJob.totalItems ? 'animate-pulse' : ''"
                  style="background: var(--app-accent);"
                  :style="{ width: `${selectedJob.totalItems ? progressPercent : (selectedJob.status === 'running' ? 35 : 0)}%` }"
                />
              </div>
              <p v-if="selectedJob.currentItemLabel" class="truncate font-mono text-[11px]" style="color: var(--app-muted);">
                {{ selectedJob.currentItemLabel }}
              </p>
            </div>
          </div>

          <div v-if="selectedJob" class="surface-inset divide-y divide-[var(--app-border)] text-sm" style="color: var(--app-ink-2);">
            <div class="flex items-center justify-between gap-3 px-4 py-2.5">
              <span>{{ t('import.jobId') }}</span>
              <code class="truncate font-mono text-xs" style="color: var(--app-ink);">{{ selectedJob.id }}</code>
            </div>
            <div class="flex items-center justify-between gap-3 px-4 py-2.5">
              <span>{{ t('import.queued') }}</span>
              <span>{{ formatDate(selectedJob.queuedAt) }}</span>
            </div>
            <div v-if="selectedJob.startedAt" class="flex items-center justify-between gap-3 px-4 py-2.5">
              <span>{{ t('import.started') }}</span>
              <span>{{ formatDate(selectedJob.startedAt) }}</span>
            </div>
            <div v-if="selectedJob.completedAt" class="flex items-center justify-between gap-3 px-4 py-2.5">
              <span>{{ t('import.completed') }}</span>
              <span>{{ formatDate(selectedJob.completedAt) }}</span>
            </div>
          </div>

          <UAlert
            v-if="selectedJob?.errorMessage"
            :title="t('import.importFailed')"
            :description="selectedJob.errorMessage"
            color="error"
            variant="soft"
          />
        </div>
      </Panel>

      <Panel
        :title="t('import.resultTitle')"
        :eyebrow="t('import.resultEyebrow')"
        :description="t('import.resultDesc')"
      >
        <div v-if="selectedJob && (parsedImportResult || parsedMissingResult || parsedAutoTagResult || parsedPixivResult || selectedJob.errorSamples.length)" class="space-y-4">
          <div v-if="parsedImportResult" class="grid gap-3 md:grid-cols-2">
            <StatCard icon="i-heroicons-sparkles" :label="t('import.newIllustrations')" :value="parsedImportResult.newIllustrations" color="green" />
            <StatCard icon="i-heroicons-document-plus" :label="t('import.newFiles')" :value="parsedImportResult.newFiles" color="blue" />
            <StatCard icon="i-heroicons-arrow-path" :label="t('import.updatedFiles')" :value="parsedImportResult.updatedFiles" color="amber" />
            <StatCard icon="i-heroicons-minus-circle" :label="t('import.skippedExisting')" :value="parsedImportResult.skippedExisting" color="orange" />
            <StatCard
              v-if="parsedImportResult.failedFiles"
              icon="i-heroicons-exclamation-triangle"
              :label="t('import.failedFiles')"
              :value="parsedImportResult.failedFiles"
              color="red"
            />
            <StatCard
              v-if="parsedImportResult.autoTagQueuedCount"
              icon="i-heroicons-sparkles"
              :label="t('import.autoTagQueuedCount')"
              :value="parsedImportResult.autoTagQueuedCount"
              color="blue"
            />
            <StatCard
              v-if="parsedImportResult.autoPixivSyncQueuedCount"
              icon="i-heroicons-cloud-arrow-down"
              :label="t('import.autoPixivSyncQueuedCount')"
              :value="parsedImportResult.autoPixivSyncQueuedCount"
              color="green"
            />
          </div>

          <div v-else-if="parsedMissingResult" class="grid gap-3 md:grid-cols-3">
            <StatCard icon="i-heroicons-document-magnifying-glass" :label="t('import.totalScanned')" :value="parsedMissingResult.totalScanned" color="blue" />
            <StatCard icon="i-heroicons-exclamation-triangle" :label="t('import.newlyMissing')" :value="parsedMissingResult.newlyMissing" color="red" />
            <StatCard icon="i-heroicons-check-circle" :label="t('import.newlyFound')" :value="parsedMissingResult.newlyFound" color="green" />
          </div>

          <div v-else-if="parsedAutoTagResult" class="grid gap-3 md:grid-cols-2">
            <StatCard icon="i-heroicons-sparkles" :label="t('import.taggedIllustrations')" :value="parsedAutoTagResult.taggedIllustrations" color="green" />
            <StatCard icon="i-heroicons-tag" :label="t('import.tagLinksAdded')" :value="parsedAutoTagResult.tagLinksAdded" color="blue" />
            <StatCard icon="i-heroicons-plus-circle" :label="t('import.newTagsCreated')" :value="parsedAutoTagResult.newTagsCreated" color="amber" />
            <StatCard icon="i-heroicons-minus-circle" :label="t('import.skippedIllustrations')" :value="parsedAutoTagResult.skippedIllustrations" color="orange" />
            <StatCard
              v-if="parsedAutoTagResult.failedIllustrations"
              icon="i-heroicons-exclamation-triangle"
              :label="t('import.failedIllustrations')"
              :value="parsedAutoTagResult.failedIllustrations"
              color="red"
            />
          </div>

          <div v-else-if="parsedPixivResult" class="space-y-3">
            <div class="grid gap-3 md:grid-cols-3">
              <StatCard icon="i-heroicons-check-circle" :label="t('import.pixivSyncedResult')" :value="parsedPixivResult.syncedIllustrations" color="green" />
              <StatCard icon="i-heroicons-user-plus" :label="t('import.pixivAuthorsCreated')" :value="parsedPixivResult.authorsCreated" color="blue" />
              <StatCard icon="i-heroicons-photo" :label="t('import.pixivAvatarsDownloaded')" :value="parsedPixivResult.avatarsDownloaded" color="amber" />
              <StatCard icon="i-heroicons-tag" :label="t('import.tagLinksAdded')" :value="parsedPixivResult.tagLinksAdded" color="blue" />
              <StatCard icon="i-heroicons-trash" :label="t('import.pixivDeletedOnSourceResult')" :value="parsedPixivResult.deletedOnSourceIllustrations" color="orange" />
              <StatCard icon="i-heroicons-question-mark-circle" :label="t('import.pixivNotMatchedResult')" :value="parsedPixivResult.notMatchedIllustrations" color="orange" />
            </div>
            <UAlert
              v-if="parsedPixivResult.stoppedEarlyReason"
              :title="t('import.pixivStoppedEarly')"
              :description="parsedPixivResult.stoppedEarlyReason"
              color="warning"
              variant="soft"
            />
          </div>

          <div
            v-if="selectedJob.errorSamples.length"
            class="surface-inset p-3"
          >
            <p class="mb-2 text-xs font-semibold" style="color: var(--app-ink);">
              {{ t('import.errorSamplesTitle', { count: selectedJob.errorSamples.length }) }}
            </p>
            <div class="max-h-52 divide-y divide-[var(--app-border)] overflow-y-auto text-xs">
              <div
                v-for="(item, index) in selectedJob.errorSamples"
                :key="`${item.itemKey}-${index}`"
                class="py-2 first:pt-0 last:pb-0"
              >
                <p class="truncate font-mono font-medium" style="color: var(--app-ink);">{{ item.itemKey }}</p>
                <p class="mt-0.5 break-all" style="color: var(--app-muted);">{{ item.reason }}</p>
              </div>
            </div>
          </div>
        </div>
        <EmptyState
          v-else
          icon="i-heroicons-arrow-up-tray"
          :title="t('import.emptyTitle')"
          :description="t('import.emptyDesc')"
        />
      </Panel>
    </div>

    <Panel
      :title="t('import.historyTitle')"
      :eyebrow="t('import.historyEyebrow')"
      :description="t('import.historyDesc')"
    >
      <template #actions>
        <UButton :label="t('common.refresh')" icon="i-heroicons-arrow-path" color="neutral" variant="ghost" size="sm" :loading="loadingHistory" @click="loadJobs" />
      </template>

      <div v-if="loadingHistory && !jobs.length" class="space-y-2">
        <USkeleton v-for="n in 4" :key="n" class="h-14 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="!jobs.length"
        icon="i-heroicons-queue-list"
        :title="t('import.historyEmptyTitle')"
        :description="t('import.historyEmptyDesc')"
      />

      <div v-else class="space-y-2">
        <button
          v-for="job in jobs"
          :key="job.id"
          type="button"
          class="flex w-full flex-wrap items-center justify-between gap-3 rounded-lg border px-4 py-3 text-left transition"
          :style="selectedJob?.id === job.id ? 'border-color: var(--app-accent); background: var(--app-surface-raised);' : 'border-color: var(--app-border); background: var(--app-surface-sub);'"
          @click="selectedJob = job"
        >
          <div class="flex min-w-0 items-center gap-2.5">
            <UBadge :label="t(`import.statuses.${job.status}`)" :color="badgeColorFor(job.status)" variant="soft" size="sm" />
            <span class="text-sm font-medium" style="color: var(--app-ink);">{{ jobTypeLabel(job.jobType) }}</span>
            <code class="hidden font-mono text-xs sm:inline" style="color: var(--app-muted);">{{ job.id.slice(0, 8) }}</code>
          </div>
          <div class="flex items-center gap-4 text-xs" style="color: var(--app-muted);">
            <span v-if="job.totalItems > 0" class="font-mono tabular-nums">{{ job.processedItems }}/{{ job.totalItems }}</span>
            <span>{{ formatDate(job.queuedAt) }}</span>
          </div>
        </button>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type {
  AutoTaggingJobResultDto,
  AutoTaggingStatusDto,
  BackgroundJobDto,
  BackgroundJobStatus,
  ImportResult,
  PagedResult,
  PixivStatusDto,
  PixivSyncJobResultDto,
  RunAutoTaggingJobRequest,
  RunPixivSyncJobRequest,
  ScanMissingResultDto,
} from '~/types/api'
import { formatDate } from '~/utils/format'

const { t } = useI18n()
const { post, get } = useApi()
const { activeJobs, refreshActiveJobs } = useActiveJobs()
const toast = useToast()

const startingImport = ref(false)
const startingMissingScan = ref(false)
const startingAutoTag = ref(false)
const startingPixivSync = ref(false)
const cancelling = ref(false)
const loadingHistory = ref(false)
const jobs = ref<BackgroundJobDto[]>([])
const selectedJob = ref<BackgroundJobDto | null>(null)
const taggingStatus = ref<AutoTaggingStatusDto | null>(null)
const loadingTaggingStatus = ref(true)
const taggingStatusError = ref(false)
const pixivStatus = ref<PixivStatusDto | null>(null)
const loadingPixivStatus = ref(true)
const pixivStatusError = ref(false)
const pixivForm = reactive({
  maxItemsInput: '',
  forceResync: false,
  retryFailed: true,
  downloadAuthorAvatars: true,
})
const autoTagForm = reactive({
  maxItemsInput: '',
  generalThreshold: '0.30',
  characterThreshold: '0.45',
  onlyUntagged: false,
  forceRetag: false,
})
let pollTimer: ReturnType<typeof setInterval> | null = null

const hasActiveImport = computed(() =>
  jobs.value.some(j => j.jobType === 'import' && isJobActive(j.status)),
)
const hasActiveMissingScan = computed(() =>
  jobs.value.some(j => j.jobType === 'missing-scan' && isJobActive(j.status)),
)
const hasActivePixaiTag = computed(() =>
  jobs.value.some(j => j.jobType === 'pixai-tag' && isJobActive(j.status)),
)
const hasActivePixivSync = computed(() =>
  jobs.value.some(j => j.jobType === 'pixiv-sync' && isJobActive(j.status)),
)

const jobStatusLabel = computed(() =>
  selectedJob.value ? t(`import.statuses.${selectedJob.value.status}`) : t('import.idle'),
)

const statusColor = computed(() =>
  selectedJob.value ? badgeColorFor(selectedJob.value.status) : 'neutral',
)

const progressPercent = computed(() => {
  if (!selectedJob.value || !selectedJob.value.totalItems) return 0
  return Math.min(100, Math.round((selectedJob.value.processedItems / selectedJob.value.totalItems) * 100))
})

const parsedImportResult = computed<ImportResult | null>(() => {
  if (!selectedJob.value || selectedJob.value.jobType !== 'import' || !selectedJob.value.resultSummaryJson) {
    return null
  }
  try {
    return JSON.parse(selectedJob.value.resultSummaryJson) as ImportResult
  } catch {
    return null
  }
})

const parsedMissingResult = computed<ScanMissingResultDto | null>(() => {
  if (!selectedJob.value || selectedJob.value.jobType !== 'missing-scan' || !selectedJob.value.resultSummaryJson) {
    return null
  }
  try {
    return JSON.parse(selectedJob.value.resultSummaryJson) as ScanMissingResultDto
  } catch {
    return null
  }
})

const parsedAutoTagResult = computed<AutoTaggingJobResultDto | null>(() => {
  if (!selectedJob.value || selectedJob.value.jobType !== 'pixai-tag' || !selectedJob.value.resultSummaryJson) {
    return null
  }
  try {
    return JSON.parse(selectedJob.value.resultSummaryJson) as AutoTaggingJobResultDto
  } catch {
    return null
  }
})

const parsedPixivResult = computed<PixivSyncJobResultDto | null>(() => {
  if (!selectedJob.value || selectedJob.value.jobType !== 'pixiv-sync' || !selectedJob.value.resultSummaryJson) {
    return null
  }
  try {
    return JSON.parse(selectedJob.value.resultSummaryJson) as PixivSyncJobResultDto
  } catch {
    return null
  }
})

function isJobActive(status: BackgroundJobStatus) {
  return status === 'queued' || status === 'running'
}

function jobTypeLabel(jobType: string) {
  return t(`import.jobTypes.${jobType}`)
}

function badgeColorFor(status: BackgroundJobStatus) {
  switch (status) {
    case 'completed':
      return 'success'
    case 'completed_with_errors':
      return 'warning'
    case 'failed':
      return 'error'
    case 'cancelled':
      return 'neutral'
    case 'running':
      return 'primary'
    default:
      return 'neutral'
  }
}

async function loadTaggingStatus() {
  loadingTaggingStatus.value = true
  taggingStatusError.value = false
  try {
    const status = await get<AutoTaggingStatusDto>('/api/tagging/status')
    taggingStatus.value = status
    if (status.categoryThresholds.general !== undefined) {
      autoTagForm.generalThreshold = String(status.categoryThresholds.general)
    }
    if (status.categoryThresholds.character !== undefined) {
      autoTagForm.characterThreshold = String(status.categoryThresholds.character)
    }
  } catch {
    taggingStatusError.value = true
  } finally {
    loadingTaggingStatus.value = false
  }
}

async function loadPixivStatus() {
  loadingPixivStatus.value = true
  pixivStatusError.value = false
  try {
    const status = await get<PixivStatusDto>('/api/pixiv/status')
    pixivStatus.value = status
    pixivForm.downloadAuthorAvatars = status.downloadAuthorAvatars
  } catch {
    pixivStatusError.value = true
  } finally {
    loadingPixivStatus.value = false
  }
}

async function startPixivSyncJob() {
  startingPixivSync.value = true
  try {
    const parsedMax = Number(pixivForm.maxItemsInput)
    const body: RunPixivSyncJobRequest = {
      maxItems: Number.isFinite(parsedMax) && parsedMax > 0 ? Math.floor(parsedMax) : undefined,
      forceResync: pixivForm.forceResync,
      retryFailed: pixivForm.retryFailed,
      downloadAuthorAvatars: pixivForm.downloadAuthorAvatars,
    }
    const job = await post<BackgroundJobDto>('/api/pixiv/jobs', body)
    selectedJob.value = job
    jobs.value = [job, ...jobs.value.filter(j => j.id !== job.id)]
    await refreshActiveJobs()
    ensurePolling()
  } catch {
    toast.add({ title: t('import.failedStartToast'), color: 'error' })
  } finally {
    startingPixivSync.value = false
  }
}

async function loadJobs() {
  loadingHistory.value = true
  try {
    const res = await get<PagedResult<BackgroundJobDto>>('/api/jobs?page=1&pageSize=20')
    jobs.value = res.items

    if (selectedJob.value) {
      const updated = res.items.find(j => j.id === selectedJob.value?.id)
      if (updated) {
        selectedJob.value = updated
      }
    } else if (res.items.length) {
      selectedJob.value = res.items.find(j => isJobActive(j.status)) ?? res.items[0] ?? null
    }

    ensurePolling()
  } finally {
    loadingHistory.value = false
  }
}

async function startJob(type: 'import' | 'missing-scan') {
  if (type === 'import') startingImport.value = true
  else startingMissingScan.value = true

  try {
    const endpoint = type === 'import' ? '/api/import/run' : '/api/jobs/missing-scan'
    const job = await post<BackgroundJobDto>(endpoint)
    selectedJob.value = job
    jobs.value = [job, ...jobs.value.filter(j => j.id !== job.id)]
    await refreshActiveJobs()
    ensurePolling()
  } catch {
    toast.add({ title: t('import.failedStartToast'), color: 'error' })
  } finally {
    startingImport.value = false
    startingMissingScan.value = false
  }
}

async function startAutoTagJob() {
  startingAutoTag.value = true
  try {
    const parsedMax = Number(autoTagForm.maxItemsInput)
    const generalVal = Number(autoTagForm.generalThreshold)
    const characterVal = Number(autoTagForm.characterThreshold)

    const body: RunAutoTaggingJobRequest = {
      onlyUntagged: autoTagForm.onlyUntagged,
      forceRetag: autoTagForm.forceRetag,
      maxItems: Number.isFinite(parsedMax) && parsedMax > 0 ? Math.floor(parsedMax) : undefined,
      categoryThresholds: {
        ...(Number.isFinite(generalVal) && generalVal > 0 ? { general: generalVal } : {}),
        ...(Number.isFinite(characterVal) && characterVal > 0 ? { character: characterVal } : {}),
      },
    }

    const job = await post<BackgroundJobDto>('/api/tagging/jobs', body)
    selectedJob.value = job
    jobs.value = [job, ...jobs.value.filter(j => j.id !== job.id)]
    await refreshActiveJobs()
    ensurePolling()
  } catch {
    toast.add({ title: t('import.failedStartToast'), color: 'error' })
  } finally {
    startingAutoTag.value = false
  }
}

async function cancelSelectedJob() {
  if (!selectedJob.value) return
  cancelling.value = true
  try {
    const updated = await post<BackgroundJobDto>(`/api/jobs/${selectedJob.value.id}/cancel`)
    selectedJob.value = updated
    jobs.value = jobs.value.map(j => (j.id === updated.id ? updated : j))
    await refreshActiveJobs()
  } finally {
    cancelling.value = false
  }
}

function ensurePolling() {
  const anyActive = jobs.value.some(j => isJobActive(j.status)) || (selectedJob.value && isJobActive(selectedJob.value.status))
  if (!anyActive) {
    stopPolling()
    return
  }

  if (pollTimer) return
  pollTimer = setInterval(async () => {
    try {
      const previousStatus = selectedJob.value?.status
      const res = await get<PagedResult<BackgroundJobDto>>('/api/jobs?page=1&pageSize=20')
      jobs.value = res.items

      if (selectedJob.value) {
        const refreshed = res.items.find(j => j.id === selectedJob.value?.id)
          ?? await get<BackgroundJobDto>(`/api/jobs/${selectedJob.value.id}`)
        selectedJob.value = refreshed

        if (previousStatus && isJobActive(previousStatus) && !isJobActive(refreshed.status)) {
          if (refreshed.status === 'completed' || refreshed.status === 'completed_with_errors') {
            toast.add({ title: t('import.completedToast'), color: 'success' })
          }
          void Promise.all([loadTaggingStatus(), loadPixivStatus()])
        }
      }

      activeJobs.value = res.items.filter(j => isJobActive(j.status))
      if (!activeJobs.value.length) {
        stopPolling()
      }
    } catch {
      stopPolling()
    }
  }, 2000)
}

function stopPolling() {
  if (pollTimer) {
    clearInterval(pollTimer)
    pollTimer = null
  }
}

onMounted(() => {
  void Promise.all([loadJobs(), loadTaggingStatus(), loadPixivStatus()])
})

onUnmounted(stopPolling)
</script>

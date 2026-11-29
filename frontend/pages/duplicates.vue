<template>
  <div class="flat-page">
    <PageHeader
      :title="t('duplicates.title')"
      :eyebrow="t('duplicates.eyebrow')"
      :description="t('duplicates.description')"
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('duplicates.groupsBadge', { count: totalGroups })" />
        <UBadge variant="soft" color="warning" :label="t('duplicates.redundantBadge', { count: totalRedundant })" />
        <UBadge v-if="totalReclaimableBytes > 0" variant="soft" color="success" :label="t('duplicates.reclaimableBadge', { size: formatFileSize(totalReclaimableBytes) })" />
        <UBadge
          v-if="data?.isScanning"
          variant="soft"
          color="primary"
          :label="t('duplicates.scanningBadge')"
        />
        <UBadge
          v-else-if="data?.lastScannedAt"
          variant="outline"
          color="neutral"
          :label="t('duplicates.lastScanned', { time: formatDateShort(data.lastScannedAt) })"
        />
      </template>
      <template #actions>
        <UButton
          icon="i-heroicons-arrow-path"
          :label="t('duplicates.scanBtn')"
          color="neutral"
          variant="outline"
          :loading="startingScan || Boolean(data?.isScanning)"
          @click="triggerScan"
        />
        <UButton
          v-if="totalGroups > 0"
          icon="i-heroicons-sparkles"
          :label="t('duplicates.resolveAll', { count: totalRedundant })"
          color="error"
          :loading="resolving"
          @click="openConfirmAll"
        />
      </template>
    </PageHeader>

    <UAlert
      v-if="data?.isScanning"
      :title="t('duplicates.scanningBadge')"
      :description="t('duplicates.scanningHint')"
      color="info"
      variant="soft"
    />

    <Panel
      v-if="items.length"
      :title="t('duplicates.policyTitle')"
      :eyebrow="t('duplicates.policyEyebrow')"
      :description="t('duplicates.policyDesc')"
    >
      <div class="space-y-4">
        <div class="grid gap-4 lg:grid-cols-[1fr_280px]">
          <UFormField :label="t('duplicates.keepRule')">
            <div class="segmented-control flex-wrap">
              <button
                v-for="option in strategyOptions"
                :key="option.value"
                type="button"
                :class="strategy === option.value ? 'segmented-control-on' : ''"
                :aria-pressed="strategy === option.value"
                @click="strategy = option.value"
              >
                <span>{{ option.label }}</span>
              </button>
            </div>
          </UFormField>

          <UFormField :label="t('duplicates.preferPath')">
            <UInput
              v-model="preferredPathPrefix"
              :placeholder="t('duplicates.preferPathPlaceholder')"
              icon="i-heroicons-folder"
            />
          </UFormField>
        </div>

        <div class="surface-inset flex flex-wrap items-center justify-between gap-3 px-4 py-3">
          <UCheckbox v-model="deletePhysicalFiles" :label="t('duplicates.deletePhysical')" />
          <span class="text-xs" :style="deletePhysicalFiles ? 'color: var(--app-danger); font-weight: 600;' : 'color: var(--app-muted);'">
            {{ deletePhysicalFiles ? t('duplicates.physicalWarning') : t('duplicates.safeHint') }}
          </span>
        </div>
      </div>
    </Panel>

    <Panel :title="t('duplicates.groupsTitle')" :eyebrow="t('duplicates.groupsEyebrow')">
      <template v-if="totalGroups > 0" #actions>
        <div class="segmented-control">
          <button
            type="button"
            :class="sortBy === 'count' ? 'segmented-control-on' : ''"
            @click="changeSort('count')"
          >
            {{ t('duplicates.sortCount') }}
          </button>
          <button
            type="button"
            :class="sortBy === 'reclaimable' ? 'segmented-control-on' : ''"
            @click="changeSort('reclaimable')"
          >
            {{ t('duplicates.sortReclaimable') }}
          </button>
        </div>
      </template>

      <div v-if="pending && !data" class="space-y-3">
        <USkeleton v-for="n in 4" :key="n" class="h-36 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        :title="t('duplicates.failedTitle')"
        :description="t('duplicates.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="!items.length && !data?.lastScannedAt && !data?.isScanning"
        icon="i-heroicons-magnifying-glass"
        :title="t('duplicates.neverScannedTitle')"
        :description="t('duplicates.neverScannedDesc')"
      >
        <template #actions>
          <UButton
            :label="t('duplicates.scanBtn')"
            icon="i-heroicons-arrow-path"
            color="primary"
            :loading="startingScan"
            @click="triggerScan"
          />
        </template>
      </EmptyState>

      <div v-else-if="!items.length && data?.isScanning" class="space-y-3">
        <USkeleton v-for="n in 3" :key="n" class="h-28 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="!items.length"
        icon="i-heroicons-document-duplicate"
        :title="t('duplicates.emptyTitle')"
        :description="t('duplicates.emptyDesc')"
      />

      <div v-else class="space-y-4">
        <article
          v-for="group in items"
          :key="group.checksum"
          class="overflow-hidden rounded-lg border"
          style="border-color: var(--app-border); background: var(--app-surface-raised);"
        >
          <div class="flex flex-col gap-2 border-b px-4 py-3 md:flex-row md:items-start md:justify-between" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <div>
              <p class="font-mono text-sm font-medium" style="color: var(--app-ink);">{{ truncateChecksum(group.checksum, 28) }}</p>
              <p class="mt-0.5 text-[12px] tabular-nums" style="color: var(--app-muted);">
                {{ t('duplicates.groupStats', { count: group.count, total: formatFileSize(group.totalSizeBytes), saves: formatFileSize(groupMetricsMap.get(group.checksum)?.reclaimableBytes ?? 0) }) }}
              </p>
            </div>
            <div class="flex flex-wrap items-center gap-2">
              <UBadge color="warning" variant="soft" :label="t('duplicates.redundantTag', { count: group.count - 1 })" />
              <UButton
                icon="i-heroicons-sparkles"
                :label="t('duplicates.cleanGroup')"
                color="error"
                variant="outline"
                size="xs"
                :loading="resolving"
                @click="() => { openConfirmGroup(group) }"
              />
            </div>
          </div>

          <div class="divide-y divide-[var(--app-border)]">
            <div
              v-for="file in group.files"
              :key="file.fileId"
              class="grid gap-3 px-4 py-3 md:grid-cols-[72px_1fr_auto]"
              :style="groupMetricsMap.get(group.checksum)?.keptFileId === file.fileId
                ? 'background: color-mix(in srgb, var(--app-ok-sub) 45%, var(--app-surface));'
                : 'background: var(--app-surface);'"
            >
              <button
                type="button"
                class="image-tile relative aspect-square cursor-zoom-in overflow-hidden rounded-md border"
                style="border-color: var(--app-border);"
                :title="t('duplicates.previewImage')"
                @click="previewFile = file"
              >
                <img :src="`/api/images/${file.fileId}/thumbnail`" :alt="file.fileName" class="h-full w-full object-cover" loading="lazy" />
              </button>

              <div class="min-w-0 self-center">
                <div class="mb-1 flex flex-wrap items-center gap-2">
                  <NuxtLink :to="`/illustrations/${file.illustrationId}`" class="truncate text-sm font-semibold hover:underline" style="color: var(--app-ink);">
                    {{ file.title || t('duplicates.untitled') }}
                  </NuxtLink>
                  <UBadge
                    v-if="groupMetricsMap.get(group.checksum)?.keptFileId === file.fileId"
                    color="success"
                    variant="soft"
                    :label="t('duplicates.willKeep')"
                    size="xs"
                  />
                  <UBadge
                    v-else
                    color="neutral"
                    variant="soft"
                    :label="t('duplicates.willRemove')"
                    size="xs"
                  />
                  <UBadge v-if="file.isMissing" color="error" variant="soft" :label="t('duplicates.missing')" size="xs" />
                  <UBadge v-if="file.source" color="neutral" variant="outline" :label="file.source" size="xs" />
                </div>
                <p class="truncate font-mono text-[11px]" style="color: var(--app-muted);">{{ file.fileName }}</p>
                <p class="truncate font-mono text-[11px]" style="color: var(--app-muted);">{{ file.filePath }}</p>
              </div>

              <div class="flex flex-wrap items-center justify-between gap-3 md:flex-col md:items-end md:justify-center">
                <div class="flex items-center gap-3 text-[12px] tabular-nums" style="color: var(--app-muted);">
                  <span>{{ formatDateShort(file.lastModified) }}</span>
                  <span>{{ file.width }} × {{ file.height }}</span>
                  <span>{{ formatFileSize(file.fileSizeBytes) }}</span>
                </div>
                <div class="flex items-center gap-1.5">
                  <UButton
                    icon="i-heroicons-magnifying-glass-plus"
                    color="neutral"
                    variant="outline"
                    size="xs"
                    :aria-label="t('duplicates.previewImage')"
                    :title="t('duplicates.previewImage')"
                    @click="() => { previewFile = file }"
                  />
                  <UButton
                    :to="`/illustrations/${file.illustrationId}`"
                    icon="i-heroicons-arrow-top-right-on-square"
                    color="neutral"
                    variant="outline"
                    size="xs"
                    :aria-label="t('duplicates.openIllustration')"
                    :title="t('duplicates.openIllustration')"
                  />
                  <UButton
                    icon="i-heroicons-check-badge"
                    :label="t('duplicates.keepOnlyThis')"
                    color="primary"
                    variant="outline"
                    size="xs"
                    :loading="resolving"
                    @click="() => { openConfirmKeepFile(group, file) }"
                  />
                </div>
              </div>
            </div>
          </div>
        </article>

        <div v-if="(data?.totalPages ?? 0) > 1" class="flex items-center justify-between gap-3 pt-2">
          <span class="font-mono text-xs tabular-nums" style="color: var(--app-muted);">
            {{ t('duplicates.pageSummary', { page, totalPages: data?.totalPages ?? 1 }) }}
          </span>
          <div class="flex items-center gap-1.5">
            <UButton
              icon="i-heroicons-chevron-left"
              color="neutral"
              variant="outline"
              size="xs"
              :disabled="page <= 1"
              @click="page = Math.max(1, page - 1)"
            />
            <UButton
              icon="i-heroicons-chevron-right"
              color="neutral"
              variant="outline"
              size="xs"
              :disabled="page >= (data?.totalPages ?? 1)"
              @click="page = Math.min(data?.totalPages ?? 1, page + 1)"
            />
          </div>
        </div>
      </div>
    </Panel>

    <UModal v-model:open="confirmResolveOpen" :title="t('duplicates.confirmTitle')">
      <template #body>
        <div v-if="pendingResolve" class="space-y-3 text-sm" style="color: var(--app-ink-2);">
          <p>
            {{ t('duplicates.scopeLabel') }}
            <strong style="color: var(--app-ink);">
              {{ pendingResolve.scopeLabel }}
            </strong>
          </p>
          <p>
            {{ t('duplicates.ruleLabel') }}
            <strong style="color: var(--app-ink);">
              {{ pendingResolve.ruleLabel }}
            </strong>
          </p>
          <div class="surface-inset space-y-1 px-4 py-3 text-xs">
            <p>{{ t('duplicates.filesToRemove') }} <strong style="color: var(--app-ink);">{{ pendingResolve.filesToRemove }}</strong></p>
            <p>{{ t('duplicates.estimatedReclaim') }} <strong style="color: var(--app-ink);">{{ formatFileSize(pendingResolve.reclaimableBytes) }}</strong></p>
            <p>{{ t('duplicates.mergeNote') }}</p>
          </div>
          <div class="pt-1">
            <UCheckbox v-model="deletePhysicalFiles" :label="t('duplicates.deletePhysical')" />
          </div>
          <p v-if="deletePhysicalFiles" class="text-xs font-semibold" style="color: var(--app-danger);">
            {{ t('duplicates.physicalConfirmWarning') }}
          </p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { confirmResolveOpen = false }" />
          <UButton :label="t('duplicates.confirmCleanup')" color="error" :loading="resolving" @click="executeResolve" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="previewOpen" :ui="{ content: 'max-w-[92vw] max-h-[92vh] p-0 bg-transparent shadow-none ring-0' }">
      <template #content>
        <div v-if="previewFile" class="relative flex flex-col items-center gap-2">
          <button
            type="button"
            class="quick-view-action absolute right-2 top-2 z-10 bg-black/60"
            :aria-label="t('duplicates.closePreview')"
            @click="previewFile = null"
          >
            <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
          </button>
          <img
            :src="`/api/images/${previewFile.fileId}/full`"
            :alt="previewFile.fileName"
            class="max-h-[85vh] max-w-[90vw] rounded-lg object-contain"
          >
          <p class="rounded-full bg-black/70 px-3 py-1 font-mono text-xs text-white/85">
            {{ previewFile.fileName }} · {{ previewFile.width }} × {{ previewFile.height }} · {{ formatFileSize(previewFile.fileSizeBytes) }}
          </p>
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type {
  DuplicateGroupDto,
  DuplicateIllustrationDto,
  DuplicateKeepStrategy,
  DuplicatePageResponseDto,
  ResolveDuplicatesRequest,
  ResolveDuplicatesResultDto,
} from '~/types/api'
import { formatDateShort, formatFileSize, truncateChecksum } from '~/utils/format'

type AutoStrategy = Exclude<DuplicateKeepStrategy, 'keep-file'>

interface PendingResolveTarget {
  request: Omit<ResolveDuplicatesRequest, 'deletePhysicalFiles'>
  scopeLabel: string
  ruleLabel: string
  filesToRemove: number
  reclaimableBytes: number
}

const { t } = useI18n()
const { post } = useApi()
const toast = useToast()

const page = ref(1)
const pageSize = 20
const sortBy = ref<'count' | 'reclaimable'>('count')

const { data, pending, error, refresh } = useLazyFetch<DuplicatePageResponseDto>('/api/duplicates', {
  query: computed(() => ({ page: page.value, pageSize, sortBy: sortBy.value })),
})

const items = computed(() => data.value?.items ?? [])
const totalGroups = computed(() => data.value?.totalGroups ?? 0)
const totalRedundant = computed(() => data.value?.totalRedundantFiles ?? 0)
const totalReclaimableBytes = computed(() => data.value?.totalReclaimableBytes ?? 0)

const strategyOptions = computed<Array<{ value: AutoStrategy; label: string }>>(() => [
  { value: 'earliest', label: t('duplicates.strategies.earliest') },
  { value: 'latest', label: t('duplicates.strategies.latest') },
  { value: 'shortest-path', label: t('duplicates.strategies.shortestPath') },
  { value: 'longest-path', label: t('duplicates.strategies.longestPath') },
])

const strategy = ref<AutoStrategy>('earliest')
const preferredPathPrefix = ref('')
const deletePhysicalFiles = ref(false)
const resolving = ref(false)
const startingScan = ref(false)
const confirmResolveOpen = ref(false)
const pendingResolve = ref<PendingResolveTarget | null>(null)
let scanPollTimer: ReturnType<typeof setInterval> | null = null

const previewFile = ref<DuplicateIllustrationDto | null>(null)
const previewOpen = computed({
  get: () => Boolean(previewFile.value),
  set: (value: boolean) => {
    if (!value) previewFile.value = null
  },
})

function computeKeptFileId(group: DuplicateGroupDto): string | undefined {
  if (!group.files.length) return undefined
  const prefix = preferredPathPrefix.value.trim().replace(/\\/g, '/').toLowerCase()

  const sorted = [...group.files].sort((a, b) => {
    if (a.isMissing !== b.isMissing) return a.isMissing ? 1 : -1

    if (prefix) {
      const aMatch = a.filePath.replace(/\\/g, '/').toLowerCase().includes(prefix)
      const bMatch = b.filePath.replace(/\\/g, '/').toLowerCase().includes(prefix)
      if (aMatch !== bMatch) return aMatch ? -1 : 1
    }

    const timeA = new Date(a.lastModified).getTime()
    const timeB = new Date(b.lastModified).getTime()

    if (strategy.value === 'latest' && timeA !== timeB) return timeB - timeA
    if (strategy.value === 'earliest' && timeA !== timeB) return timeA - timeB
    if (strategy.value === 'shortest-path' && a.filePath.length !== b.filePath.length) {
      return a.filePath.length - b.filePath.length
    }
    if (strategy.value === 'longest-path' && a.filePath.length !== b.filePath.length) {
      return b.filePath.length - a.filePath.length
    }

    if (timeA !== timeB) return timeA - timeB
    const pathCmp = a.filePath.localeCompare(b.filePath, undefined, { sensitivity: 'accent' })
    if (pathCmp !== 0) return pathCmp
    return a.fileId.localeCompare(b.fileId)
  })

  return sorted[0]?.fileId
}

// O(1) precomputed cache per visible page so template never sorts inside v-for
const groupMetricsMap = computed(() => {
  const map = new Map<string, { keptFileId?: string; reclaimableBytes: number }>()
  for (const group of items.value) {
    const keptFileId = computeKeptFileId(group)
    const reclaimableBytes = group.files
      .filter(f => f.fileId !== keptFileId)
      .reduce((sum, f) => sum + f.fileSizeBytes, 0)
    map.set(group.checksum, { keptFileId, reclaimableBytes })
  }
  return map
})

function strategyLabel(value: AutoStrategy): string {
  return strategyOptions.value.find(opt => opt.value === value)?.label || value
}

function changeSort(next: 'count' | 'reclaimable') {
  if (sortBy.value === next) return
  sortBy.value = next
  page.value = 1
}

function stopScanPoll() {
  if (scanPollTimer) {
    clearInterval(scanPollTimer)
    scanPollTimer = null
  }
}

watch(() => data.value?.isScanning, (scanningNow, prevScanning) => {
  if (scanningNow && !scanPollTimer) {
    scanPollTimer = setInterval(() => {
      void refresh()
    }, 2500)
  } else if (!scanningNow) {
    stopScanPoll()
    if (prevScanning) {
      toast.add({ title: t('duplicates.scanCompletedToast'), color: 'success' })
    }
  }
}, { immediate: true })

onUnmounted(stopScanPoll)

async function triggerScan() {
  startingScan.value = true
  try {
    await post('/api/duplicates/scan')
    toast.add({ title: t('duplicates.scanStartedToast'), color: 'success' })
    await refresh()
  } finally {
    startingScan.value = false
  }
}

function openConfirmAll() {
  if (!totalGroups.value) return
  const prefix = preferredPathPrefix.value.trim()
  pendingResolve.value = {
    request: {
      strategy: strategy.value,
      preferredPathPrefix: prefix || undefined,
    },
    scopeLabel: t('duplicates.scopeAll', { count: totalGroups.value }),
    ruleLabel: prefix
      ? t('duplicates.rulePrefer', { rule: strategyLabel(strategy.value), prefix })
      : strategyLabel(strategy.value),
    filesToRemove: totalRedundant.value,
    reclaimableBytes: totalReclaimableBytes.value,
  }
  confirmResolveOpen.value = true
}

function openConfirmGroup(group: DuplicateGroupDto) {
  const prefix = preferredPathPrefix.value.trim()
  pendingResolve.value = {
    request: {
      strategy: strategy.value,
      checksums: [group.checksum],
      preferredPathPrefix: prefix || undefined,
    },
    scopeLabel: t('duplicates.scopeGroup', { checksum: truncateChecksum(group.checksum, 18), count: group.count }),
    ruleLabel: prefix
      ? t('duplicates.rulePrefer', { rule: strategyLabel(strategy.value), prefix })
      : strategyLabel(strategy.value),
    filesToRemove: Math.max(0, group.count - 1),
    reclaimableBytes: groupMetricsMap.value.get(group.checksum)?.reclaimableBytes ?? 0,
  }
  confirmResolveOpen.value = true
}

function openConfirmKeepFile(group: DuplicateGroupDto, file: DuplicateIllustrationDto) {
  const removeBytes = group.files
    .filter(f => f.fileId !== file.fileId)
    .reduce((sum, f) => sum + f.fileSizeBytes, 0)

  pendingResolve.value = {
    request: {
      strategy: 'keep-file',
      checksums: [group.checksum],
      keepFileId: file.fileId,
    },
    scopeLabel: t('duplicates.scopeGroup', { checksum: truncateChecksum(group.checksum, 18), count: group.count }),
    ruleLabel: t('duplicates.ruleKeepOnly', { file: file.fileName }),
    filesToRemove: Math.max(0, group.count - 1),
    reclaimableBytes: removeBytes,
  }
  confirmResolveOpen.value = true
}

async function executeResolve() {
  if (!pendingResolve.value) return
  resolving.value = true
  try {
    const result = await post<ResolveDuplicatesResultDto>('/api/duplicates/resolve', {
      ...pendingResolve.value.request,
      deletePhysicalFiles: deletePhysicalFiles.value,
    })

    const parts = [
      t('duplicates.removedSummary', { count: result.filesRemoved }),
      t('duplicates.reclaimedSummary', { size: formatFileSize(result.reclaimedBytes) }),
    ]
    if (result.physicalFilesDeleted > 0) {
      parts.push(t('duplicates.diskDeletedSummary', { count: result.physicalFilesDeleted }))
    }
    if (result.physicalFilesFailed > 0) {
      parts.push(t('duplicates.diskFailedSummary', { count: result.physicalFilesFailed }))
    }

    toast.add({
      title: t('duplicates.cleanedTitle', { count: result.groupsProcessed }),
      description: parts.join(' · '),
      color: result.physicalFilesFailed > 0 ? 'warning' : 'success',
    })

    confirmResolveOpen.value = false
    pendingResolve.value = null
    await refresh()
    if (page.value > 1 && !items.value.length && (data.value?.totalPages ?? 0) > 0) {
      page.value = data.value!.totalPages
    }
  } finally {
    resolving.value = false
  }
}
</script>

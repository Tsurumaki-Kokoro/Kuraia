<template>
  <div class="flat-page">
    <PageHeader
      title="Duplicate Review"
      eyebrow="Cleanup"
      description="Choose a retention rule, preview which file is kept in each checksum group, and remove redundant copies in one click."
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${data?.length ?? 0} groups`" />
        <UBadge variant="soft" color="warning" :label="`${totalRedundant} redundant copies`" />
        <UBadge v-if="totalReclaimableBytes > 0" variant="soft" color="success" :label="`${formatFileSize(totalReclaimableBytes)} reclaimable`" />
      </template>
      <template v-if="data?.length" #actions>
        <UButton
          icon="i-heroicons-sparkles"
          :label="`Resolve all (${totalRedundant})`"
          color="error"
          :loading="resolving"
          @click="openConfirmAll"
        />
      </template>
    </PageHeader>

    <Panel
      v-if="data?.length"
      title="Retention policy"
      eyebrow="One-click cleanup"
      description="Non-missing files and matching path keywords are prioritized before applying the selected rule."
    >
      <div class="space-y-4">
        <div class="grid gap-4 lg:grid-cols-[1fr_280px]">
          <UFormField label="Keep rule">
            <div class="segmented-control flex-wrap">
              <button
                v-for="option in strategyOptions"
                :key="option.value"
                type="button"
                :class="strategy === option.value ? 'segmented-control-on' : ''"
                @click="strategy = option.value"
              >
                <span>{{ option.label }}</span>
              </button>
            </div>
          </UFormField>

          <UFormField label="Prefer path containing (optional)">
            <UInput
              v-model="preferredPathPrefix"
              placeholder="e.g. Archive/ or Pixiv"
              icon="i-heroicons-folder"
            />
          </UFormField>
        </div>

        <div class="flex flex-wrap items-center justify-between gap-3 rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <label class="flex cursor-pointer items-center gap-2.5 text-sm" style="color: var(--app-ink);">
            <input
              v-model="deletePhysicalFiles"
              type="checkbox"
              class="h-4 w-4 rounded accent-[var(--app-accent)]"
            >
            <span>Also delete redundant files from disk</span>
          </label>
          <span class="text-xs" :style="deletePhysicalFiles ? 'color: var(--app-danger); font-weight: 600;' : 'color: var(--app-muted);'">
            {{ deletePhysicalFiles ? 'Warning: physical files on disk will be permanently deleted.' : 'Safe mode: only removes duplicate DB records (kept file untouched).' }}
          </span>
        </div>
      </div>
    </Panel>

    <Panel title="Duplicate groups" eyebrow="Results">
      <div v-if="pending" class="space-y-3">
        <USkeleton v-for="n in 4" :key="n" class="h-36 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        title="Failed to load duplicates"
        description="Could not fetch duplicate groups from the server."
      >
        <template #actions>
          <UButton label="Retry" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="!data?.length"
        icon="i-heroicons-document-duplicate"
        title="No duplicate files found"
        description="The archive currently has no checksum groups with more than one file."
      />

      <div v-else class="space-y-4">
        <article
          v-for="group in data"
          :key="group.checksum"
          class="rounded-lg border p-4"
          style="border-color: var(--app-border); background: var(--app-surface-raised);"
        >
          <div class="mb-4 flex flex-col gap-2 md:flex-row md:items-start md:justify-between">
            <div>
              <p class="flat-kicker mb-1">Duplicate group</p>
              <p class="font-mono text-sm" style="color: var(--app-ink);">{{ truncateChecksum(group.checksum, 28) }}</p>
              <p class="mt-1 text-[12px]" style="color: var(--app-muted);">
                {{ group.count }} copies · {{ formatFileSize(group.totalSizeBytes) }} total · saves {{ formatFileSize(groupReclaimableBytes(group)) }}
              </p>
            </div>
            <div class="flex flex-wrap items-center gap-2">
              <UBadge color="warning" variant="soft" :label="`${group.count - 1} redundant`" />
              <UButton
                icon="i-heroicons-sparkles"
                label="Clean group"
                color="error"
                variant="outline"
                size="xs"
                :loading="resolving"
                @click="() => { openConfirmGroup(group) }"
              />
            </div>
          </div>

          <div class="grid gap-2">
            <div
              v-for="file in group.files"
              :key="file.fileId"
              class="grid gap-3 rounded-lg border p-2 md:grid-cols-[72px_1fr_auto]"
              :style="pickKeptFileId(group) === file.fileId
                ? 'border-color: var(--app-ok); background: color-mix(in srgb, var(--app-ok-sub) 45%, var(--app-surface));'
                : 'border-color: var(--app-border); background: var(--app-surface);'"
            >
              <button
                type="button"
                class="image-tile relative aspect-square cursor-zoom-in overflow-hidden rounded-md border"
                style="border-color: var(--app-border);"
                title="Preview full image"
                @click="previewFile = file"
              >
                <img :src="`/api/images/${file.fileId}/thumbnail`" :alt="file.fileName" class="h-full w-full object-cover" loading="lazy" />
              </button>

              <div class="min-w-0 self-center">
                <div class="mb-1 flex flex-wrap items-center gap-2">
                  <NuxtLink :to="`/illustrations/${file.illustrationId}`" class="truncate text-sm font-semibold hover:underline" style="color: var(--app-ink);">
                    {{ file.title || '(untitled)' }}
                  </NuxtLink>
                  <UBadge
                    v-if="pickKeptFileId(group) === file.fileId"
                    color="success"
                    variant="soft"
                    label="Will keep"
                    size="xs"
                  />
                  <UBadge
                    v-else
                    color="neutral"
                    variant="soft"
                    label="Will remove"
                    size="xs"
                  />
                  <UBadge v-if="file.isMissing" color="error" variant="soft" label="Missing" size="xs" />
                  <UBadge v-if="file.source" color="neutral" variant="outline" :label="file.source" size="xs" />
                </div>
                <p class="truncate font-mono text-[11px]" style="color: var(--app-muted);">{{ file.fileName }}</p>
                <p class="truncate font-mono text-[11px]" style="color: var(--app-faint);">{{ file.filePath }}</p>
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
                    aria-label="Preview image"
                    title="Preview"
                    @click="() => { previewFile = file }"
                  />
                  <UButton
                    :to="`/illustrations/${file.illustrationId}`"
                    icon="i-heroicons-arrow-top-right-on-square"
                    color="neutral"
                    variant="outline"
                    size="xs"
                    aria-label="Open illustration"
                    title="Open detail"
                  />
                  <UButton
                    icon="i-heroicons-check-badge"
                    label="Keep only this"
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
      </div>
    </Panel>

    <UModal v-model:open="confirmResolveOpen" title="Confirm duplicate cleanup">
      <template #body>
        <div v-if="pendingResolve" class="space-y-3 text-sm" style="color: var(--app-ink-2);">
          <p>
            Scope:
            <strong style="color: var(--app-ink);">
              {{ pendingResolve.scopeLabel }}
            </strong>
          </p>
          <p>
            Retention rule:
            <strong style="color: var(--app-ink);">
              {{ pendingResolve.ruleLabel }}
            </strong>
          </p>
          <div class="rounded-lg border px-4 py-3 text-xs space-y-1" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p>Files to remove: <strong style="color: var(--app-ink);">{{ pendingResolve.filesToRemove }}</strong></p>
            <p>Estimated space reclaimed: <strong style="color: var(--app-ink);">{{ formatFileSize(pendingResolve.reclaimableBytes) }}</strong></p>
            <p>Tags and authors from removed records will be merged into the kept illustration.</p>
          </div>
          <label class="flex cursor-pointer items-center gap-2.5 pt-1 text-sm" style="color: var(--app-ink);">
            <input
              v-model="deletePhysicalFiles"
              type="checkbox"
              class="h-4 w-4 rounded accent-[var(--app-accent)]"
            >
            <span>Also delete redundant files from disk</span>
          </label>
          <p v-if="deletePhysicalFiles" class="text-xs font-semibold" style="color: var(--app-danger);">
            Physical files on disk will be permanently deleted and cannot be recovered from Trash.
          </p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton label="Cancel" color="neutral" variant="outline" @click="() => { confirmResolveOpen = false }" />
          <UButton label="Confirm cleanup" color="error" :loading="resolving" @click="executeResolve" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="previewOpen" :ui="{ content: 'max-w-[92vw] max-h-[92vh] p-0 bg-transparent shadow-none ring-0' }">
      <template #content>
        <div v-if="previewFile" class="relative flex flex-col items-center gap-2">
          <button
            type="button"
            class="quick-view-action absolute right-2 top-2 z-10 bg-black/60"
            aria-label="Close preview"
            @click="previewFile = null"
          >
            <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
          </button>
          <img
            :src="`/api/images/${previewFile.fileId}/full`"
            :alt="previewFile.fileName"
            class="max-h-[85vh] max-w-[90vw] rounded-xl object-contain"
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

const { post } = useApi()
const toast = useToast()
const { data, pending, error, refresh } = useLazyFetch<DuplicateGroupDto[]>('/api/duplicates')

const strategyOptions: Array<{ value: AutoStrategy; label: string }> = [
  { value: 'earliest', label: 'Earliest (保留最早)' },
  { value: 'latest', label: 'Latest (保留最新)' },
  { value: 'shortest-path', label: 'Shortest path (最短路径)' },
  { value: 'longest-path', label: 'Longest path (最长路径)' },
]

const strategy = ref<AutoStrategy>('earliest')
const preferredPathPrefix = ref('')
const deletePhysicalFiles = ref(false)
const resolving = ref(false)
const confirmResolveOpen = ref(false)
const pendingResolve = ref<PendingResolveTarget | null>(null)

const previewFile = ref<DuplicateIllustrationDto | null>(null)
const previewOpen = computed({
  get: () => Boolean(previewFile.value),
  set: (value: boolean) => {
    if (!value) previewFile.value = null
  },
})

const totalRedundant = computed(() => (data.value ?? []).reduce((sum, group) => sum + Math.max(0, group.count - 1), 0))
const totalReclaimableBytes = computed(() => (data.value ?? []).reduce((sum, group) => sum + groupReclaimableBytes(group), 0))

function strategyLabel(value: AutoStrategy): string {
  return strategyOptions.find(opt => opt.value === value)?.label || value
}

function pickKeptFileId(group: DuplicateGroupDto): string | undefined {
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

function groupReclaimableBytes(group: DuplicateGroupDto): number {
  const keptId = pickKeptFileId(group)
  return group.files
    .filter(f => f.fileId !== keptId)
    .reduce((sum, f) => sum + f.fileSizeBytes, 0)
}

function openConfirmAll() {
  const groups = data.value ?? []
  if (!groups.length) return
  const prefix = preferredPathPrefix.value.trim()
  pendingResolve.value = {
    request: {
      strategy: strategy.value,
      preferredPathPrefix: prefix || undefined,
    },
    scopeLabel: `All ${groups.length} duplicate groups`,
    ruleLabel: prefix ? `${strategyLabel(strategy.value)} · prefer "${prefix}"` : strategyLabel(strategy.value),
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
    scopeLabel: `Group ${truncateChecksum(group.checksum, 18)} (${group.count} copies)`,
    ruleLabel: prefix ? `${strategyLabel(strategy.value)} · prefer "${prefix}"` : strategyLabel(strategy.value),
    filesToRemove: Math.max(0, group.count - 1),
    reclaimableBytes: groupReclaimableBytes(group),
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
    scopeLabel: `Group ${truncateChecksum(group.checksum, 18)} (${group.count} copies)`,
    ruleLabel: `Keep only "${file.fileName}"`,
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
      `Removed ${result.filesRemoved} duplicate files`,
      `Reclaimed ${formatFileSize(result.reclaimedBytes)}`,
    ]
    if (result.physicalFilesDeleted > 0) {
      parts.push(`Deleted ${result.physicalFilesDeleted} files on disk`)
    }
    if (result.physicalFilesFailed > 0) {
      parts.push(`${result.physicalFilesFailed} disk deletes failed`)
    }

    toast.add({
      title: `Cleaned ${result.groupsProcessed} duplicate groups`,
      description: parts.join(' · '),
      color: result.physicalFilesFailed > 0 ? 'warning' : 'success',
    })

    confirmResolveOpen.value = false
    pendingResolve.value = null
    await refresh()
  } finally {
    resolving.value = false
  }
}
</script>

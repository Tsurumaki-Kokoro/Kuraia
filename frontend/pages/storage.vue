<template>
  <div class="flat-page">
    <PageHeader
      :title="t('storage.title')"
      :eyebrow="t('storage.eyebrow')"
      :description="t('storage.description')"
    >
      <template #actions>
        <UButton :label="t('storage.scanMissing')" icon="i-heroicons-magnifying-glass" color="primary" :loading="scanning" @click="scanMissing" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('storage.rootsBadge', { count: roots?.length ?? 0 })" />
      </template>
    </PageHeader>

    <div v-if="rootsPending" class="grid gap-4 md:grid-cols-2">
      <USkeleton v-for="n in 2" :key="n" class="h-36 rounded-xl" />
    </div>

    <EmptyState
      v-else-if="rootsError"
      icon="i-heroicons-exclamation-triangle"
      :title="t('storage.failedTitle')"
      :description="t('storage.failedDesc')"
    >
      <template #actions>
        <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="() => { refreshRoots() }" />
      </template>
    </EmptyState>

    <div v-else class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      <div
        v-for="root in roots"
        :key="root.name"
        class="flat-stat cursor-pointer transition hover:-translate-y-px"
        :style="selectedRoot === root.name ? 'border-color: var(--app-accent); box-shadow: 0 0 0 1px var(--app-accent);' : ''"
        @click="selectRoot(root.name)"
      >
        <div class="mb-4 flex items-start justify-between gap-3">
          <div>
            <p class="flat-kicker">{{ t('storage.rootEyebrow') }}</p>
            <h3 class="text-lg font-semibold tracking-tight" style="color: var(--app-ink);">{{ root.name }}</h3>
          </div>
          <div class="flex flex-wrap justify-end gap-1.5">
            <UBadge
              :label="root.isConfigured ? t('storage.configured') : t('storage.unconfigured')"
              :color="root.isConfigured ? 'success' : 'warning'"
              variant="soft"
            />
            <UBadge
              v-if="root.isConfigured"
              :label="root.isOnline === false ? t('storage.offline') : t('storage.online')"
              :color="root.isOnline === false ? 'error' : 'neutral'"
              variant="soft"
            />
            <UBadge
              v-if="root.isReadOnly"
              :label="t('storage.readOnly')"
              color="neutral"
              variant="outline"
            />
            <UBadge
              v-if="root.autoTagOnImport"
              :label="t('storage.autoTagOnImport')"
              color="info"
              variant="soft"
            />
            <UBadge
              v-if="root.autoPixivSyncOnImport"
              :label="t('storage.autoPixivSyncOnImport')"
              color="primary"
              variant="soft"
            />
          </div>
        </div>
        <p class="mb-4 min-h-10 break-all font-mono text-xs" style="color: var(--app-muted);">{{ root.rootDirectory || t('storage.noDir') }}</p>
        <div class="grid grid-cols-2 gap-3 text-sm">
          <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker text-[10px]">{{ t('storage.files') }}</p>
            <p class="mt-1 font-semibold tabular-nums" style="color: var(--app-ink);">{{ root.fileCount }}</p>
          </div>
          <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="flat-kicker text-[10px]">{{ t('storage.missing') }}</p>
            <p class="mt-1 font-semibold tabular-nums" style="color: var(--app-ink);">{{ root.missingFileCount }}</p>
          </div>
        </div>
      </div>
    </div>

    <UAlert
      v-if="scanResult"
      :title="t('storage.scanAlertTitle', { count: scanResult.totalScanned })"
      :description="t('storage.scanAlertDesc', { missing: scanResult.newlyMissing, found: scanResult.newlyFound })"
      color="info"
      variant="soft"
    >
      <template v-if="scanResult.newlyMissing > 0" #actions>
        <UButton :to="{ path: '/illustrations', query: { hasMissingFiles: 'true' } }" :label="t('storage.reviewMissing')" size="xs" color="info" variant="outline" />
      </template>
    </UAlert>

    <Panel :title="t('storage.browserTitle')" :eyebrow="t('storage.browserEyebrow')" :description="t('storage.browserDesc')">
      <template #actions>
        <div class="flat-toolbar">
          <USelect v-model="selectedRoot" :items="rootOptions" :placeholder="t('storage.selectRoot')" class="w-48" />
          <UInput v-model="browsePath" :placeholder="t('storage.subpathPlaceholder')" class="w-56" @keyup.enter="doBrowse" />
          <UButton :label="t('storage.up')" color="neutral" variant="outline" :disabled="!canGoUp" @click="goUp" />
          <UButton :label="t('storage.browse')" color="primary" :disabled="!selectedRoot" @click="doBrowse" />
        </div>
      </template>

      <div v-if="browsePending" class="space-y-2">
        <USkeleton v-for="n in 6" :key="n" class="h-10 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="browseError"
        icon="i-heroicons-exclamation-triangle"
        :title="t('storage.browseFailedTitle')"
        :description="t('storage.browseFailedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" color="primary" @click="doBrowse" />
        </template>
      </EmptyState>

      <EmptyState
        v-else-if="selectedRoot && browseResult && !browseResult.entries.length"
        icon="i-heroicons-folder"
        :title="t('storage.dirEmptyTitle')"
        :description="t('storage.dirEmptyDesc')"
      />

      <EmptyState
        v-else-if="!browseResult"
        icon="i-heroicons-folder-open"
        :title="t('storage.selectPromptTitle')"
        :description="t('storage.selectPromptDesc')"
      />

      <div v-else class="space-y-3">
        <div class="flex flex-wrap items-center justify-between gap-2 rounded-lg border px-4 py-2.5 text-sm" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <div class="flex flex-wrap items-center gap-1 font-mono text-xs" style="color: var(--app-muted);">
            <button type="button" class="font-semibold hover:underline" style="color: var(--app-ink);" @click="enterDir('')">
              {{ browseResult.rootName }}
            </button>
            <template v-for="(crumb, idx) in breadcrumbs" :key="crumb.path">
              <span>/</span>
              <button
                type="button"
                class="hover:underline"
                :style="idx === breadcrumbs.length - 1 ? 'color: var(--app-ink); font-weight: 600;' : ''"
                @click="enterDir(crumb.path)"
              >
                {{ crumb.label }}
              </button>
            </template>
          </div>

          <div class="segmented-control">
            <button
              v-for="filter in entryFilters"
              :key="filter.value"
              type="button"
              :class="entryFilter === filter.value ? 'segmented-control-on' : ''"
              @click="entryFilter = filter.value"
            >
              {{ filter.label }}
            </button>
          </div>
        </div>

        <EmptyState
          v-if="!filteredEntries.length"
          icon="i-heroicons-funnel"
          :title="t('storage.noMatchesTitle')"
          :description="t('storage.noMatchesDesc')"
        />

        <div v-else class="space-y-1.5">
          <component
            :is="entry.isDirectory ? 'button' : 'div'"
            v-for="entry in filteredEntries"
            :key="entry.relativePath"
            :type="entry.isDirectory ? 'button' : undefined"
            class="grid w-full items-center gap-3 rounded-lg border px-4 py-2.5 text-left transition md:grid-cols-[auto_1fr_auto_auto]"
            :class="entry.isDirectory ? 'cursor-pointer hover:border-[var(--app-accent)]' : ''"
            style="border-color: var(--app-border); background: var(--app-surface-raised);"
            @click="entry.isDirectory ? enterDir(entry.relativePath) : undefined"
          >
            <UIcon
              :name="entry.isDirectory ? 'i-heroicons-folder' : 'i-heroicons-document'"
              class="h-5 w-5"
              :class="entry.isDirectory ? 'text-amber-500' : ''"
              :style="!entry.isDirectory ? 'color: var(--app-muted);' : ''"
            />
            <div class="min-w-0">
              <p class="truncate text-sm font-medium" style="color: var(--app-ink);">{{ entry.name }}</p>
              <p class="truncate font-mono text-xs" style="color: var(--app-muted);">{{ entry.relativePath }}</p>
            </div>
            <UBadge
              v-if="!entry.isDirectory"
              variant="soft"
              :color="entry.hasIllustration ? 'primary' : 'neutral'"
              :label="entry.hasIllustration ? t('storage.inDb') : t('storage.unindexed')"
            />
            <span class="font-mono text-xs tabular-nums" style="color: var(--app-muted);">{{ entry.fileSizeBytes ? formatFileSize(entry.fileSizeBytes) : '' }}</span>
          </component>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { StorageRootStatDto, ScanMissingResultDto, BrowseResultDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'

const { t } = useI18n()
const { post } = useApi()
const scanning = ref(false)
const scanResult = ref<ScanMissingResultDto | null>(null)
const selectedRoot = ref('')
const browsePath = ref('')
const entryFilter = ref<'all' | 'indexed' | 'unindexed'>('all')

const entryFilters = computed(() => [
  { value: 'all' as const, label: t('storage.filters.all') },
  { value: 'indexed' as const, label: t('storage.filters.indexed') },
  { value: 'unindexed' as const, label: t('storage.filters.unindexed') },
])

const { data: roots, pending: rootsPending, error: rootsError, refresh: refreshRoots } = useLazyFetch<StorageRootStatDto[]>('/api/storage-roots')

const rootOptions = computed(() => (roots.value ?? []).map(root => ({ label: root.name, value: root.name })))

const { data: browseResult, pending: browsePending, error: browseError, refresh: refreshBrowse } = useLazyFetch<BrowseResultDto>(
  computed(() => selectedRoot.value ? `/api/storage-roots/${selectedRoot.value}/browse` : '/api/storage-roots//browse'),
  {
    query: computed(() => ({ path: browsePath.value })),
    immediate: false,
  },
)

const breadcrumbs = computed(() => {
  const parts = (browseResult.value?.path || '').split('/').filter(Boolean)
  return parts.map((label, idx) => ({
    label,
    path: parts.slice(0, idx + 1).join('/'),
  }))
})

const filteredEntries = computed(() => {
  const entries = browseResult.value?.entries ?? []
  if (entryFilter.value === 'all') return entries
  if (entryFilter.value === 'indexed') return entries.filter(e => e.isDirectory || e.hasIllustration)
  return entries.filter(e => !e.isDirectory && !e.hasIllustration)
})

const canGoUp = computed(() => Boolean(browsePath.value))

watch(selectedRoot, (nextRoot) => {
  if (!nextRoot) return
  browsePath.value = ''
  nextTick(() => refreshBrowse())
})

function selectRoot(rootName: string) {
  selectedRoot.value = rootName
}

async function scanMissing() {
  scanning.value = true
  try {
    scanResult.value = await post<ScanMissingResultDto>('/api/storage-roots/scan-missing')
    refreshRoots()
  } finally {
    scanning.value = false
  }
}

function doBrowse() {
  if (!selectedRoot.value) return
  refreshBrowse()
}

function enterDir(path: string) {
  browsePath.value = path
  nextTick(() => refreshBrowse())
}

function goUp() {
  if (!browsePath.value) return
  const parts = browsePath.value.split('/').filter(Boolean)
  parts.pop()
  browsePath.value = parts.join('/')
  nextTick(() => refreshBrowse())
}
</script>

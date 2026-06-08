<template>
  <div class="flat-page">
    <PageHeader
      title="Storage"
      eyebrow="Operations"
      description="Monitor configured roots, scan for missing files, and browse the underlying directory structure alongside database coverage."
    >
      <template #actions>
        <UButton label="Scan missing files" icon="i-heroicons-magnifying-glass" color="primary" :loading="scanning" @click="scanMissing" />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${roots?.length ?? 0} roots`" />
      </template>
    </PageHeader>

    <div v-if="rootsPending" class="grid gap-4 md:grid-cols-2">
      <USkeleton v-for="n in 2" :key="n" class="h-36 rounded-xl" />
    </div>

    <div v-else class="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
      <div
        v-for="root in roots"
        :key="root.name"
        class="flat-stat"
      >
        <div class="mb-4 flex items-start justify-between gap-3">
          <div>
            <p class="flat-kicker">Root</p>
            <h3 class="text-lg font-semibold tracking-tight text-neutral-900">{{ root.name }}</h3>
          </div>
          <UBadge
            :label="root.isConfigured ? 'Configured' : 'Unconfigured'"
            :color="root.isConfigured ? 'success' : 'warning'"
            variant="soft"
          />
        </div>
        <p class="mb-4 min-h-10 text-sm text-neutral-500">{{ root.rootDirectory || 'No root directory configured' }}</p>
        <div class="grid grid-cols-2 gap-3 text-sm">
          <div class="rounded-lg border border-neutral-200 bg-white px-4 py-3">
            <p class="flat-kicker text-[10px]">Files</p>
            <p class="mt-1 font-semibold text-neutral-900">{{ root.fileCount }}</p>
          </div>
          <div class="rounded-lg border border-neutral-200 bg-white px-4 py-3">
            <p class="flat-kicker text-[10px]">Missing</p>
            <p class="mt-1 font-semibold text-neutral-900">{{ root.missingFileCount }}</p>
          </div>
        </div>
      </div>
    </div>

    <UAlert
      v-if="scanResult"
      :title="`Scanned ${scanResult.totalScanned} files`"
      :description="`Newly missing: ${scanResult.newlyMissing}, newly found: ${scanResult.newlyFound}`"
      color="info"
      variant="soft"
    />

    <Panel title="Directory browser" eyebrow="Filesystem" description="Compare physical folders with what the database already knows about each file.">
      <template #actions>
        <div class="flat-toolbar">
          <USelect v-model="selectedRoot" :items="rootOptions" placeholder="Select root" class="w-48" />
          <UInput v-model="browsePath" placeholder="Path" class="w-64" @keyup.enter="doBrowse" />
          <UButton label="Up" color="neutral" variant="outline" :disabled="!canGoUp" @click="goUp" />
          <UButton label="Browse" color="primary" :disabled="!selectedRoot" @click="doBrowse" />
        </div>
      </template>

      <div v-if="browsePending" class="space-y-2">
        <USkeleton v-for="n in 6" :key="n" class="h-10 rounded-lg" />
      </div>

      <EmptyState
        v-else-if="selectedRoot && browseResult && !browseResult.entries.length"
        icon="i-heroicons-folder"
        title="Directory is empty"
        description="The selected path has no visible files or subdirectories."
      />

      <EmptyState
        v-else-if="!browseResult"
        icon="i-heroicons-folder-open"
        title="Select a root to browse"
        description="Choose a configured storage root and optionally enter a subpath."
      />

      <div v-else class="space-y-3">
        <div class="rounded-lg border border-neutral-200 bg-neutral-50 px-4 py-3 text-sm text-neutral-500">
          {{ browseResult.rootName }} · {{ browseResult.path }}
        </div>

        <div class="space-y-2">
          <button
            v-for="entry in browseResult.entries"
            :key="entry.relativePath"
            type="button"
            class="grid w-full gap-2 rounded-lg border border-neutral-200 bg-neutral-50 px-4 py-3 text-left transition-colors hover:bg-white md:grid-cols-[auto_1fr_auto_auto]"
            @click="entry.isDirectory ? enterDir(entry.relativePath) : undefined"
          >
            <UIcon
              :name="entry.isDirectory ? 'i-heroicons-folder' : 'i-heroicons-document'"
              class="mt-0.5 h-5 w-5"
              :class="entry.isDirectory ? 'text-amber-500' : 'text-neutral-400'"
            />
            <div class="min-w-0">
              <p class="truncate text-sm font-medium text-neutral-900">{{ entry.name }}</p>
              <p class="truncate text-xs text-neutral-500">{{ entry.relativePath }}</p>
            </div>
            <UBadge v-if="entry.hasIllustration" variant="soft" color="primary" label="In DB" />
            <span class="text-xs text-neutral-500">{{ entry.fileSizeBytes ? formatFileSize(entry.fileSizeBytes) : '' }}</span>
          </button>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { StorageRootStatDto, ScanMissingResultDto, BrowseResultDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'

const { post } = useApi()
const scanning = ref(false)
const scanResult = ref<ScanMissingResultDto | null>(null)
const selectedRoot = ref('')
const browsePath = ref('')

const { data: roots, pending: rootsPending, refresh: refreshRoots } = useLazyFetch<StorageRootStatDto[]>('/api/storage-roots')

const rootOptions = computed(() => (roots.value ?? []).map(root => ({ label: root.name, value: root.name })))

const { data: browseResult, pending: browsePending, refresh: refreshBrowse } = useLazyFetch<BrowseResultDto>(
  computed(() => selectedRoot.value ? `/api/storage-roots/${selectedRoot.value}/browse` : '/api/storage-roots//browse'),
  {
    query: computed(() => ({ path: browsePath.value })),
    immediate: false,
  },
)

const canGoUp = computed(() => Boolean(browsePath.value && browsePath.value.includes('/')) || Boolean(browsePath.value))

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

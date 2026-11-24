<template>
  <div class="flat-page">
    <PageHeader
      title="Trash"
      eyebrow="Recovery"
      description="Soft-deleted illustrations live here until restored or permanently removed."
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${data?.totalItems ?? 0} items`" />
      </template>
    </PageHeader>

    <Panel title="Deleted illustrations" eyebrow="Queue">
      <template v-if="data?.items?.length" #actions>
        <div class="flex flex-wrap items-center gap-2">
          <UButton
            :label="allPageSelected ? 'Deselect page' : 'Select page'"
            color="neutral"
            variant="outline"
            size="sm"
            @click="toggleSelectAllPage"
          />
          <template v-if="selectedIds.length">
            <UBadge color="primary" variant="soft" :label="`${selectedIds.length} selected`" />
            <UButton
              label="Restore selected"
              icon="i-heroicons-arrow-uturn-left"
              color="primary"
              variant="outline"
              size="sm"
              :loading="bulkBusy"
              @click="bulkRestore"
            />
            <UButton
              label="Delete selected"
              icon="i-heroicons-trash"
              color="error"
              variant="outline"
              size="sm"
              :loading="bulkBusy"
              @click="() => { bulkDeleteModalOpen = true }"
            />
          </template>
        </div>
      </template>

      <!-- Loading -->
      <div v-if="pending" class="grid gap-3 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
        <USkeleton v-for="n in 8" :key="n" class="aspect-[3/4] rounded-lg" />
      </div>

      <!-- Error -->
      <EmptyState
        v-else-if="error"
        icon="i-heroicons-exclamation-triangle"
        title="Failed to load trash"
        description="Could not fetch deleted illustrations from the server."
      >
        <template #actions>
          <UButton label="Retry" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <!-- Empty -->
      <EmptyState
        v-else-if="!data?.items?.length"
        icon="i-heroicons-trash"
        title="Trash is empty"
        description="No illustrations are currently waiting for recovery or permanent deletion."
      />

      <!-- Thumbnail cards -->
      <div v-else class="grid gap-3 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
        <div
          v-for="item in data.items"
          :key="item.id"
          class="flat-panel-strong overflow-hidden transition"
          :style="selectedSet.has(item.id) ? 'border-color: var(--app-accent); box-shadow: 0 0 0 1px var(--app-accent);' : ''"
        >
          <!-- Thumbnail -->
          <div
            class="image-tile relative aspect-[3/4] overflow-hidden rounded-t-[7px]"
          >
            <button
              type="button"
              class="h-full w-full cursor-zoom-in"
              aria-label="Preview deleted illustration"
              @click="previewItem = item"
            >
              <img
                v-if="item.mainFile"
                :src="`/api/images/${item.mainFile.id}/thumbnail`"
                :alt="item.title || ''"
                class="h-full w-full object-cover opacity-75 transition hover:opacity-100"
                loading="lazy"
              />
              <div v-else class="flex h-full items-center justify-center">
                <UIcon name="i-heroicons-photo" class="h-8 w-8 opacity-40" style="color: var(--app-muted);" />
              </div>
            </button>

            <!-- Select button -->
            <button
              type="button"
              class="timeline-tile-icon absolute left-2 top-2 z-10"
              :class="selectedSet.has(item.id) ? 'timeline-tile-icon-on' : ''"
              :aria-pressed="selectedSet.has(item.id)"
              aria-label="Select item"
              @click.stop="toggleSelected(item.id)"
            >
              <UIcon :name="selectedSet.has(item.id) ? 'i-heroicons-check' : 'i-heroicons-plus'" class="h-4 w-4" />
            </button>

            <!-- Deleted overlay badge -->
            <div class="pointer-events-none absolute right-2 top-2">
              <span
                class="inline-flex items-center rounded px-1.5 py-0.5 text-[10px] font-semibold uppercase"
                style="background: var(--app-danger); color: #fff;"
              >
                Deleted
              </span>
            </div>
          </div>

          <!-- Info + actions -->
          <div class="p-3 space-y-2">
            <div>
              <NuxtLink
                :to="{ path: `/illustrations/${item.id}`, query: { includeDeleted: 'true' } }"
                class="block truncate text-[13px] font-semibold hover:underline"
                style="color: var(--app-ink);"
              >
                {{ item.title || '(untitled)' }}
              </NuxtLink>
              <p class="text-[11px]" style="color: var(--app-muted);">
                Deleted {{ item.deletedAt ? formatDate(item.deletedAt) : '—' }}
              </p>
            </div>

            <div class="flex gap-1.5">
              <UButton
                label="Restore"
                color="primary"
                variant="outline"
                size="xs"
                class="flex-1"
                @click="restoreItem(item.id)"
              />
              <UButton
                :to="{ path: `/illustrations/${item.id}`, query: { includeDeleted: 'true' } }"
                icon="i-heroicons-arrow-top-right-on-square"
                color="neutral"
                variant="ghost"
                size="xs"
                aria-label="Open detail"
              />
              <UButton
                icon="i-heroicons-trash"
                color="error"
                variant="ghost"
                size="xs"
                aria-label="Delete permanently"
                @click="confirmDelete(item)"
              />
            </div>
          </div>
        </div>
      </div>

      <!-- Pagination -->
      <div v-if="data && data.totalPages > 1" class="mt-6 flex justify-center">
        <UPagination v-model:page="page" :total="data.totalItems" :items-per-page="pageSize" show-edges />
      </div>
    </Panel>

    <!-- Permanent delete confirm -->
    <UModal v-model:open="deleteModalOpen" title="Permanent delete">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          Permanently delete <strong style="color: var(--app-ink);">{{ deleteTarget?.title || '(untitled)' }}</strong>?
          This removes the record and its thumbnail files and cannot be undone.
        </p>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton label="Cancel" color="neutral" variant="outline" @click="() => { deleteModalOpen = false }" />
          <UButton label="Delete permanently" color="error" @click="doHardDelete" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="bulkDeleteModalOpen" title="Permanent bulk delete">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          Permanently delete <strong style="color: var(--app-ink);">{{ selectedIds.length }}</strong> selected illustrations?
          This removes the records and their thumbnail files and cannot be undone.
        </p>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton label="Cancel" color="neutral" variant="outline" @click="() => { bulkDeleteModalOpen = false }" />
          <UButton label="Delete permanently" color="error" :loading="bulkBusy" @click="bulkHardDelete" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="previewOpen" :ui="{ content: 'max-w-[92vw] max-h-[92vh] p-0 bg-transparent shadow-none ring-0' }">
      <template #content>
        <div v-if="previewItem?.mainFile" class="relative flex flex-col items-center gap-2">
          <button
            type="button"
            class="quick-view-action absolute right-2 top-2 z-10 bg-black/60"
            aria-label="Close preview"
            @click="previewItem = null"
          >
            <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
          </button>
          <img
            :src="`/api/images/${previewItem.mainFile.id}/full`"
            :alt="previewItem.title || ''"
            class="max-h-[86vh] max-w-[90vw] rounded-xl object-contain"
          >
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { BulkIllustrationResult, IllustrationListItemDto } from '~/types/api'
import { formatDate } from '~/utils/format'

const { del, post } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const deleteModalOpen = ref(false)
const bulkDeleteModalOpen = ref(false)
const deleteTarget = ref<IllustrationListItemDto | null>(null)
const previewItem = ref<IllustrationListItemDto | null>(null)
const selectedIds = ref<string[]>([])
const bulkBusy = ref(false)

const previewOpen = computed({
  get: () => Boolean(previewItem.value),
  set: (value: boolean) => {
    if (!value) previewItem.value = null
  },
})

const { data, pending, error, refresh } = useLazyFetch<{ items: IllustrationListItemDto[]; totalItems: number; totalPages: number }>(
  '/api/illustrations/trash',
  { query: computed(() => ({ page: page.value, pageSize })) },
)

const selectedSet = computed(() => new Set(selectedIds.value))
const allPageSelected = computed(() => {
  const items = data.value?.items ?? []
  return items.length > 0 && items.every(item => selectedSet.value.has(item.id))
})

watch(() => data.value?.items, (items) => {
  const valid = new Set((items ?? []).map(item => item.id))
  selectedIds.value = selectedIds.value.filter(id => valid.has(id))
})

function toggleSelected(id: string) {
  selectedIds.value = selectedSet.value.has(id)
    ? selectedIds.value.filter(existing => existing !== id)
    : [...selectedIds.value, id]
}

function toggleSelectAllPage() {
  const items = data.value?.items ?? []
  if (allPageSelected.value) {
    selectedIds.value = []
  } else {
    selectedIds.value = items.map(item => item.id)
  }
}

async function restoreItem(id: string) {
  await post(`/api/illustrations/${id}/restore`)
  toast.add({ title: 'Illustration restored', color: 'success' })
  refresh()
}

async function bulkRestore() {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    const result = await post<BulkIllustrationResult>('/api/illustrations/bulk', {
      illustrationIds: selectedIds.value,
      action: 'restore',
    })
    toast.add({ title: 'Restored', description: `${result.affected} items restored`, color: 'success' })
    selectedIds.value = []
    await refresh()
  } finally {
    bulkBusy.value = false
  }
}

async function bulkHardDelete() {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    await Promise.all(selectedIds.value.map(id => del(`/api/illustrations/${id}/permanent`)))
    toast.add({ title: 'Permanently deleted', description: `${selectedIds.value.length} items removed`, color: 'success' })
    selectedIds.value = []
    bulkDeleteModalOpen.value = false
    await refresh()
  } finally {
    bulkBusy.value = false
  }
}

function confirmDelete(item: IllustrationListItemDto) {
  deleteTarget.value = item
  deleteModalOpen.value = true
}

async function doHardDelete() {
  if (!deleteTarget.value) return
  await del(`/api/illustrations/${deleteTarget.value.id}/permanent`)
  toast.add({ title: 'Permanently deleted', color: 'success' })
  deleteModalOpen.value = false
  refresh()
}
</script>

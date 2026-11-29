<template>
  <div class="flat-page">
    <PageHeader
      :title="t('trash.title')"
      :eyebrow="t('trash.eyebrow')"
      :description="t('trash.description')"
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('trash.itemsBadge', { count: data?.totalItems ?? 0 })" />
      </template>
    </PageHeader>

    <Panel :title="t('trash.panelTitle')" :eyebrow="t('trash.panelEyebrow')">
      <template v-if="data?.items?.length" #actions>
        <div class="flex flex-wrap items-center gap-2">
          <UButton
            :label="allPageSelected ? t('trash.deselectPage') : t('trash.selectPage')"
            color="neutral"
            variant="outline"
            size="sm"
            @click="toggleSelectAllPage"
          />
          <template v-if="selectedIds.length">
            <UBadge color="primary" variant="soft" :label="t('trash.selectedBadge', { count: selectedIds.length })" />
            <UButton
              :label="t('trash.restoreSelected')"
              icon="i-heroicons-arrow-uturn-left"
              color="primary"
              variant="outline"
              size="sm"
              :loading="bulkBusy"
              @click="bulkRestore"
            />
            <UButton
              :label="t('trash.deleteSelected')"
              icon="i-heroicons-trash"
              color="error"
              variant="outline"
              size="sm"
              :loading="bulkBusy"
              @click="openBulkDeleteModal"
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
        :title="t('trash.failedTitle')"
        :description="t('trash.failedDesc')"
      >
        <template #actions>
          <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="refresh()" />
        </template>
      </EmptyState>

      <!-- Empty -->
      <EmptyState
        v-else-if="!data?.items?.length"
        icon="i-heroicons-trash"
        :title="t('trash.emptyTitle')"
        :description="t('trash.emptyDesc')"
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
            class="image-tile relative aspect-[3/4] overflow-hidden rounded-t-lg"
          >
            <button
              type="button"
              class="h-full w-full cursor-zoom-in"
              :aria-label="t('trash.previewAria')"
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
              :aria-label="t('trash.selectAria')"
              @click.stop="toggleSelected(item.id)"
            >
              <UIcon :name="selectedSet.has(item.id) ? 'i-heroicons-check' : 'i-heroicons-plus'" class="h-4 w-4" />
            </button>

            <!-- Deleted overlay badge -->
            <div class="pointer-events-none absolute right-2 top-2">
              <span
                class="inline-flex items-center rounded px-1.5 py-0.5 text-[10px] font-semibold uppercase"
                style="background: var(--app-danger-badge-bg); color: var(--app-danger-fg);"
              >
                {{ t('trash.deletedBadge') }}
              </span>
            </div>
          </div>

          <!-- Info + actions -->
          <div class="space-y-2 p-3">
            <div>
              <NuxtLink
                :to="{ path: `/illustrations/${item.id}`, query: { includeDeleted: 'true' } }"
                class="block truncate text-[13px] font-semibold hover:underline"
                style="color: var(--app-ink);"
              >
                {{ item.title || t('trash.untitled') }}
              </NuxtLink>
              <p class="text-[11px]" style="color: var(--app-muted);">
                {{ t('trash.deletedAt', { date: item.deletedAt ? formatDate(item.deletedAt) : '—' }) }}
              </p>
            </div>

            <div class="flex gap-1.5">
              <UButton
                :label="t('common.restore')"
                color="primary"
                variant="outline"
                size="xs"
                class="flex-1"
                :loading="restoringId === item.id"
                @click="restoreItem(item.id)"
              />
              <UButton
                :to="{ path: `/illustrations/${item.id}`, query: { includeDeleted: 'true' } }"
                icon="i-heroicons-arrow-top-right-on-square"
                color="neutral"
                variant="ghost"
                size="xs"
                :aria-label="t('trash.openDetail')"
              />
              <UButton
                icon="i-heroicons-trash"
                color="error"
                variant="ghost"
                size="xs"
                :aria-label="t('trash.deletePermAria')"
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
    <UModal v-model:open="deleteModalOpen" :title="t('trash.confirmSingleTitle')">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('trash.confirmSinglePrefix') }}
          <strong style="color: var(--app-ink);">{{ deleteTarget?.title || t('trash.untitled') }}</strong>?
          {{ t('trash.confirmSingleDesc') }}
        </p>
        <div
          class="mt-3 space-y-1.5 rounded-lg border p-3"
          style="border-color: var(--app-border); background: var(--app-surface-sub);"
        >
          <UCheckbox v-model="deletePhysicalFiles" :label="t('trash.deletePhysicalOption')" />
          <p
            class="text-xs"
            :class="deletePhysicalFiles ? 'font-semibold' : ''"
            :style="deletePhysicalFiles ? 'color: var(--app-danger);' : 'color: var(--app-muted);'"
          >
            {{ deletePhysicalFiles ? t('trash.deletePhysicalWarning') : t('trash.deletePhysicalHint') }}
          </p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { deleteModalOpen = false }" />
          <UButton :label="t('trash.deletePermanently')" color="error" :loading="deletingSingle" @click="doHardDelete" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="bulkDeleteModalOpen" :title="t('trash.confirmBulkTitle')">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('trash.confirmBulkDesc', { count: selectedIds.length }) }}
        </p>
        <div
          class="mt-3 space-y-1.5 rounded-lg border p-3"
          style="border-color: var(--app-border); background: var(--app-surface-sub);"
        >
          <UCheckbox v-model="deletePhysicalFiles" :label="t('trash.deletePhysicalOption')" />
          <p
            class="text-xs"
            :class="deletePhysicalFiles ? 'font-semibold' : ''"
            :style="deletePhysicalFiles ? 'color: var(--app-danger);' : 'color: var(--app-muted);'"
          >
            {{ deletePhysicalFiles ? t('trash.deletePhysicalWarning') : t('trash.deletePhysicalHint') }}
          </p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { bulkDeleteModalOpen = false }" />
          <UButton :label="t('trash.deletePermanently')" color="error" :loading="bulkBusy" @click="bulkHardDelete" />
        </div>
      </template>
    </UModal>

    <UModal v-model:open="previewOpen" :ui="{ content: 'max-w-[92vw] max-h-[92vh] p-0 bg-transparent shadow-none ring-0' }">
      <template #content>
        <div v-if="previewItem?.mainFile" class="relative flex flex-col items-center gap-2">
          <button
            type="button"
            class="quick-view-action absolute right-2 top-2 z-10 bg-black/60"
            :aria-label="t('trash.closePreview')"
            @click="previewItem = null"
          >
            <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
          </button>
          <img
            :src="`/api/images/${previewItem.mainFile.id}/full`"
            :alt="previewItem.title || ''"
            class="max-h-[86vh] max-w-[90vw] rounded-lg object-contain"
          >
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { BulkIllustrationResult, HardDeleteIllustrationSummaryDto, IllustrationListItemDto } from '~/types/api'
import { formatDate } from '~/utils/format'

const { t } = useI18n()
const { del, post } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const deleteModalOpen = ref(false)
const bulkDeleteModalOpen = ref(false)
const deletePhysicalFiles = ref(false)
const deleteTarget = ref<IllustrationListItemDto | null>(null)
const previewItem = ref<IllustrationListItemDto | null>(null)
const selectedIds = ref<string[]>([])
const bulkBusy = ref(false)
const restoringId = ref<string | null>(null)
const deletingSingle = ref(false)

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
  restoringId.value = id
  try {
    await post(`/api/illustrations/${id}/restore`)
    toast.add({ title: t('trash.restoredToast'), color: 'success' })
    refresh()
  } finally {
    restoringId.value = null
  }
}

async function bulkRestore() {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    const result = await post<BulkIllustrationResult>('/api/illustrations/bulk', {
      illustrationIds: selectedIds.value,
      action: 'restore',
    })
    toast.add({ title: t('trash.bulkRestoredTitle'), description: t('trash.bulkRestoredDesc', { count: result.affected }), color: 'success' })
    selectedIds.value = []
    await refresh()
  } finally {
    bulkBusy.value = false
  }
}

function buildDeleteSummaryDescription(summary: HardDeleteIllustrationSummaryDto, baseDesc?: string) {
  const parts: string[] = []
  if (baseDesc) parts.push(baseDesc)
  if (summary.physicalFilesDeleted > 0) {
    parts.push(t('trash.physicalDeletedSummary', { count: summary.physicalFilesDeleted }))
  }
  if (summary.physicalFilesSkippedReadOnly > 0 || summary.physicalFilesFailed > 0) {
    parts.push(t('trash.physicalSkippedWarning', {
      readonly: summary.physicalFilesSkippedReadOnly,
      failed: summary.physicalFilesFailed,
    }))
  }
  return parts.length > 0 ? parts.join(' ') : undefined
}

function openBulkDeleteModal() {
  deletePhysicalFiles.value = false
  bulkDeleteModalOpen.value = true
}

async function bulkHardDelete() {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    const summary = await post<HardDeleteIllustrationSummaryDto>('/api/illustrations/trash/permanent-delete', {
      illustrationIds: selectedIds.value,
      deletePhysicalFiles: deletePhysicalFiles.value,
    })
    toast.add({
      title: t('trash.bulkDeletedTitle'),
      description: buildDeleteSummaryDescription(
        summary,
        t('trash.bulkDeletedDesc', { count: summary.deletedIllustrations }),
      ),
      color: summary.physicalFilesFailed > 0 || summary.physicalFilesSkippedReadOnly > 0 ? 'warning' : 'success',
    })
    selectedIds.value = []
    bulkDeleteModalOpen.value = false
    await refresh()
  } finally {
    bulkBusy.value = false
  }
}

function confirmDelete(item: IllustrationListItemDto) {
  deleteTarget.value = item
  deletePhysicalFiles.value = false
  deleteModalOpen.value = true
}

async function doHardDelete() {
  if (!deleteTarget.value) return
  deletingSingle.value = true
  try {
    const summary = await del<HardDeleteIllustrationSummaryDto>(
      `/api/illustrations/${deleteTarget.value.id}/permanent?deletePhysicalFiles=${deletePhysicalFiles.value}`,
    )
    toast.add({
      title: t('trash.hardDeletedToast'),
      description: buildDeleteSummaryDescription(summary),
      color: summary.physicalFilesFailed > 0 || summary.physicalFilesSkippedReadOnly > 0 ? 'warning' : 'success',
    })
    deleteModalOpen.value = false
    refresh()
  } finally {
    deletingSingle.value = false
  }
}
</script>

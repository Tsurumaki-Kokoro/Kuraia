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

      <!-- Loading -->
      <div v-if="pending" class="grid gap-3 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
        <USkeleton v-for="n in 8" :key="n" class="aspect-[3/4] rounded-lg" />
      </div>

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
          class="flat-panel-strong overflow-hidden"
        >
          <!-- Thumbnail -->
          <div class="relative aspect-[3/4] overflow-hidden rounded-t-[9px] bg-neutral-100">
            <img
              v-if="item.mainFile"
              :src="`/api/images/${item.mainFile.id}/thumbnail`"
              :alt="item.title || ''"
              class="h-full w-full object-cover opacity-60"
              loading="lazy"
            />
            <div v-else class="flex h-full items-center justify-center">
              <UIcon name="i-heroicons-photo" class="h-8 w-8 text-neutral-300" />
            </div>

            <!-- Deleted overlay badge -->
            <div class="absolute left-2 top-2">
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
              <p class="truncate text-[13px] font-semibold" style="color: var(--app-ink);">
                {{ item.title || '(untitled)' }}
              </p>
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
                icon="i-heroicons-trash"
                color="error"
                variant="ghost"
                size="xs"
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
          <UButton label="Cancel" color="neutral" variant="outline" @click="deleteModalOpen = false" />
          <UButton label="Delete permanently" color="error" @click="doHardDelete" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { IllustrationListItemDto } from '~/types/api'
import { formatDate } from '~/utils/format'

const { del, post } = useApi()
const toast = useToast()
const page = ref(1)
const pageSize = 20
const deleteModalOpen = ref(false)
const deleteTarget = ref<IllustrationListItemDto | null>(null)

const { data, pending, refresh } = useLazyFetch<{ items: IllustrationListItemDto[]; totalItems: number; totalPages: number }>(
  '/api/illustrations/trash',
  { query: computed(() => ({ page: page.value, pageSize })) },
)

async function restoreItem(id: string) {
  await post(`/api/illustrations/${id}/restore`)
  toast.add({ title: 'Illustration restored', color: 'success' })
  refresh()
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

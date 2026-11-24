<template>
  <div class="flat-page">
    <PageHeader
      title="Duplicate Review"
      eyebrow="Cleanup"
      description="Checksum groups with repeated files. Compare paths and open the record that should keep the canonical file."
    >
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`${data?.length ?? 0} groups`" />
        <UBadge variant="soft" color="warning" :label="`${totalRedundant} redundant copies`" />
      </template>
    </PageHeader>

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
                {{ group.count }} copies · {{ formatFileSize(group.totalSizeBytes) }} total
              </p>
            </div>
            <UBadge color="warning" variant="soft" :label="`${group.count - 1} redundant`" />
          </div>

          <div class="grid gap-2">
            <div
              v-for="(file, index) in group.files"
              :key="file.fileId"
              class="grid gap-3 rounded-lg border p-2 md:grid-cols-[72px_1fr_auto]"
              style="border-color: var(--app-border); background: var(--app-surface);"
            >
              <button
                type="button"
                class="image-tile relative aspect-square overflow-hidden rounded-md border cursor-zoom-in"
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
                  <UBadge v-if="index === 0" color="primary" variant="soft" label="First" size="xs" />
                </div>
                <p class="truncate font-mono text-[11px]" style="color: var(--app-muted);">{{ file.fileName }}</p>
                <p class="truncate font-mono text-[11px]" style="color: var(--app-faint);">{{ file.filePath }}</p>
              </div>

              <div class="flex flex-wrap items-center justify-between gap-3 md:flex-col md:items-end md:justify-center">
                <div class="flex items-center gap-3 text-[12px] tabular-nums" style="color: var(--app-muted);">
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
                    icon="i-heroicons-trash"
                    label="Trash"
                    color="error"
                    variant="outline"
                    size="xs"
                    :loading="trashingId === file.illustrationId"
                    @click="moveToTrash(file)"
                  />
                </div>
              </div>
            </div>
          </div>
        </article>
      </div>
    </Panel>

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
import type { DuplicateGroupDto, DuplicateIllustrationDto } from '~/types/api'
import { formatFileSize, truncateChecksum } from '~/utils/format'

const { del } = useApi()
const toast = useToast()
const { data, pending, error, refresh } = useLazyFetch<DuplicateGroupDto[]>('/api/duplicates')

const previewFile = ref<DuplicateIllustrationDto | null>(null)
const previewOpen = computed({
  get: () => Boolean(previewFile.value),
  set: (value: boolean) => {
    if (!value) previewFile.value = null
  },
})
const trashingId = ref<string | null>(null)

const totalRedundant = computed(() => (data.value ?? []).reduce((sum, group) => sum + Math.max(0, group.count - 1), 0))

async function moveToTrash(file: DuplicateIllustrationDto) {
  trashingId.value = file.illustrationId
  try {
    await del(`/api/illustrations/${file.illustrationId}`)
    toast.add({
      title: 'Moved to trash',
      description: `${file.fileName} can be restored from Trash.`,
      color: 'success',
    })
    await refresh()
  } finally {
    trashingId.value = null
  }
}
</script>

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
        v-else-if="!data?.length"
        icon="i-heroicons-document-duplicate"
        title="No duplicate files found"
        description="The archive currently has no checksum groups with more than one file."
      />

      <div v-else class="space-y-4">
        <article
          v-for="group in data"
          :key="group.checksum"
          class="rounded-lg border bg-white p-4"
          style="border-color: var(--app-border);"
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
              class="grid gap-3 rounded-lg border bg-white p-2 md:grid-cols-[72px_1fr_auto]"
              style="border-color: var(--app-border);"
            >
              <NuxtLink
                :to="`/illustrations/${file.illustrationId}`"
                class="image-tile relative aspect-square overflow-hidden rounded-md border"
                style="border-color: var(--app-border);"
              >
                <img :src="`/api/images/${file.fileId}/thumbnail`" :alt="file.fileName" class="h-full w-full object-cover" loading="lazy" />
              </NuxtLink>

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

              <div class="flex items-center justify-between gap-4 md:flex-col md:items-end md:justify-center">
                <span class="text-[12px] tabular-nums" style="color: var(--app-muted);">{{ file.width }} x {{ file.height }}</span>
                <span class="text-[12px] tabular-nums" style="color: var(--app-muted);">{{ formatFileSize(file.fileSizeBytes) }}</span>
                <UButton :to="`/illustrations/${file.illustrationId}`" icon="i-heroicons-arrow-top-right-on-square" color="neutral" variant="outline" aria-label="Open illustration" />
              </div>
            </div>
          </div>
        </article>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { DuplicateGroupDto } from '~/types/api'
import { formatFileSize, truncateChecksum } from '~/utils/format'

const { data, pending } = useLazyFetch<DuplicateGroupDto[]>('/api/duplicates')

const totalRedundant = computed(() => (data.value ?? []).reduce((sum, group) => sum + Math.max(0, group.count - 1), 0))
</script>

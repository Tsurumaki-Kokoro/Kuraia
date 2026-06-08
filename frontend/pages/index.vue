<template>
  <div class="flat-page">
    <PageHeader
      title="Overview"
      eyebrow="Collection health"
      description="A working surface for the library: what is indexed, what needs cleanup, and where to continue."
    >
      <template #meta>
        <UBadge v-if="stats" variant="soft" color="neutral" :label="`${stats.basicCounts.activeIllustrations.toLocaleString()} active illustrations`" />
      </template>
      <template #actions>
        <UButton to="/illustrations" label="Open workbench" icon="i-heroicons-photo" color="primary" />
        <UButton to="/import" label="Run import" icon="i-heroicons-arrow-up-tray" color="neutral" variant="outline" />
      </template>
    </PageHeader>

    <div v-if="pending" class="grid gap-3 md:grid-cols-3 xl:grid-cols-5">
      <USkeleton v-for="n in 5" :key="n" class="h-28 rounded-lg" />
    </div>
    <div v-else-if="stats" class="grid gap-3 md:grid-cols-3 xl:grid-cols-5">
      <StatCard icon="i-heroicons-photo" label="Active" :value="stats.basicCounts.activeIllustrations" color="green" description="Visible in library" />
      <StatCard icon="i-heroicons-document" label="Files" :value="stats.basicCounts.totalFiles" color="blue" description="Indexed assets" />
      <StatCard icon="i-heroicons-star" label="Favorites" :value="stats.basicCounts.favoriteCount" color="amber" description="Marked for reuse" />
      <StatCard icon="i-heroicons-tag" label="Untagged" :value="stats.basicCounts.untaggedCount" color="orange" description="Needs metadata" />
      <StatCard icon="i-heroicons-document-duplicate" label="Duplicate files" :value="stats.basicCounts.duplicateFileCount" color="red" description="Checksum matches" />
    </div>

    <div class="grid gap-4 xl:grid-cols-[1fr_360px]">
      <Panel title="Continue organizing" eyebrow="Queue" description="Fast routes into the main cleanup work.">
        <div v-if="stats" class="grid gap-2 md:grid-cols-2">
          <NuxtLink
            v-for="item in actionItems"
            :key="item.to"
            :to="item.to"
            class="flex items-center justify-between rounded-lg border bg-white px-4 py-3 transition hover:-translate-y-px hover:shadow-sm"
            style="border-color: var(--app-border);"
          >
            <span class="min-w-0">
              <span class="block text-sm font-semibold" style="color: var(--app-ink);">{{ item.label }}</span>
              <span class="block text-xs" style="color: var(--app-muted);">{{ item.description }}</span>
            </span>
            <span class="font-mono text-sm font-semibold tabular-nums" style="color: var(--app-ink);">{{ item.count.toLocaleString() }}</span>
          </NuxtLink>
        </div>
        <div v-else class="grid gap-2 md:grid-cols-2">
          <USkeleton v-for="n in 4" :key="n" class="h-16 rounded-lg" />
        </div>
      </Panel>

      <Panel title="Top tags" eyebrow="Metadata">
        <template #actions>
          <UButton to="/tags" label="Manage" color="neutral" variant="ghost" trailing-icon="i-heroicons-arrow-right" />
        </template>
        <div v-if="pending" class="space-y-1.5">
          <USkeleton v-for="n in 8" :key="n" class="h-9 rounded-lg" />
        </div>
        <div v-else class="space-y-1">
          <NuxtLink
            v-for="tag in stats?.topTags ?? []"
            :key="tag.id"
            :to="{ path: '/illustrations', query: { tagIds: [tag.id] } }"
            class="flex items-center justify-between rounded-md px-3 py-2 transition hover:bg-white"
            style="background: var(--app-surface-sub);"
          >
            <span class="min-w-0">
              <span class="block truncate text-[13px] font-medium" style="color: var(--app-ink);">{{ tag.name }}</span>
              <span class="block text-[11px]" style="color: var(--app-faint);">{{ tag.category || 'Uncategorized' }}</span>
            </span>
            <span class="shrink-0 text-[13px] font-semibold tabular-nums" style="color: var(--app-ink-2);">{{ tag.usageCount }}</span>
          </NuxtLink>
        </div>
      </Panel>
    </div>

    <div class="grid gap-4 xl:grid-cols-[1fr_360px]">
      <Panel title="Recent additions" eyebrow="Imported">
        <template #actions>
          <UButton to="/illustrations" label="View all" color="neutral" variant="ghost" trailing-icon="i-heroicons-arrow-right" />
        </template>
        <div v-if="recentPending" class="grid grid-cols-3 gap-2 md:grid-cols-6 xl:grid-cols-8">
          <USkeleton v-for="n in 8" :key="n" class="aspect-square rounded-lg" />
        </div>
        <EmptyState
          v-else-if="!recentItems.length"
          icon="i-heroicons-photo"
          title="No illustrations yet"
          description="Run an import to start building the archive."
        />
        <div v-else class="grid grid-cols-3 gap-2 md:grid-cols-6 xl:grid-cols-8">
          <NuxtLink
            v-for="item in recentItems"
            :key="item.id"
            :to="`/illustrations/${item.id}`"
            class="image-tile group relative aspect-square overflow-hidden rounded-lg border"
            style="border-color: var(--app-border);"
          >
            <img
              v-if="item.mainFile"
              :src="`/api/images/${item.mainFile.id}/thumbnail`"
              :alt="item.title || ''"
              class="h-full w-full object-cover transition group-hover:scale-[1.02]"
              loading="lazy"
            />
            <UIcon v-else name="i-heroicons-photo" class="absolute inset-0 m-auto h-6 w-6 text-neutral-300" />
          </NuxtLink>
        </div>
      </Panel>

      <Panel title="Storage mix" eyebrow="Files">
        <template #actions>
          <UButton to="/storage" label="Details" color="neutral" variant="ghost" trailing-icon="i-heroicons-arrow-right" />
        </template>
        <div v-if="pending" class="space-y-1.5">
          <USkeleton v-for="n in 5" :key="n" class="h-10 rounded-lg" />
        </div>
        <div v-else class="space-y-1">
          <div
            v-for="ext in stats?.fileStats.byExtension.slice(0, 8) ?? []"
            :key="ext.extension"
            class="grid grid-cols-[48px_1fr_auto] items-center gap-3 rounded-md px-3 py-2"
            style="background: var(--app-surface-sub);"
          >
            <span class="rounded px-1.5 py-0.5 text-center font-mono text-[11px] font-semibold uppercase" style="background: var(--app-border); color: var(--app-ink-2);">
              {{ ext.extension.replace('.', '') }}
            </span>
            <span class="text-[13px]" style="color: var(--app-ink-2);">{{ ext.count }} files</span>
            <span class="text-[12px] tabular-nums" style="color: var(--app-muted);">{{ formatFileSize(ext.totalSizeBytes) }}</span>
          </div>
        </div>
      </Panel>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { StatsDto, IllustrationListItemDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'

const { data: stats, pending } = useLazyFetch<StatsDto>('/api/stats')

const { data: recentData, pending: recentPending } = useLazyFetch<{ items: IllustrationListItemDto[] }>(
  '/api/illustrations',
  { query: { page: 1, pageSize: 8, sortBy: 'createdAt', sortDirection: 'desc' } },
)

const recentItems = computed(() => recentData.value?.items ?? [])

const actionItems = computed(() => {
  if (!stats.value) return []
  return [
    {
      label: 'Untagged illustrations',
      description: 'Add classification tags',
      count: stats.value.basicCounts.untaggedCount,
      to: '/illustrations',
    },
    {
      label: 'Unattributed illustrations',
      description: 'Link creator records',
      count: stats.value.basicCounts.unattributedCount,
      to: '/illustrations',
    },
    {
      label: 'Missing files',
      description: 'Check storage roots',
      count: stats.value.basicCounts.missingFileCount,
      to: { path: '/illustrations', query: { hasMissingFiles: 'true' } },
    },
    {
      label: 'Duplicate groups',
      description: 'Review repeated assets',
      count: stats.value.basicCounts.duplicateGroupCount,
      to: '/duplicates',
    },
  ]
})
</script>

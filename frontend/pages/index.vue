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
    <EmptyState
      v-else-if="statsError"
      icon="i-heroicons-exclamation-triangle"
      title="Failed to load overview"
      description="Could not fetch library statistics from the server."
    >
      <template #actions>
        <UButton label="Retry" icon="i-heroicons-arrow-path" color="primary" @click="() => { refreshStats(); refreshRecent() }" />
      </template>
    </EmptyState>
    <div v-else-if="stats" class="grid gap-3 md:grid-cols-3 xl:grid-cols-5">
      <NuxtLink to="/illustrations" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-photo" label="Active" :value="stats.basicCounts.activeIllustrations" color="green" description="Visible in library" />
      </NuxtLink>
      <NuxtLink to="/storage" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-document" label="Files" :value="stats.basicCounts.totalFiles" color="blue" description="Indexed assets" />
      </NuxtLink>
      <NuxtLink :to="{ path: '/illustrations', query: { isFavorite: 'true' } }" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-star" label="Favorites" :value="stats.basicCounts.favoriteCount" color="amber" description="View starred items" />
      </NuxtLink>
      <NuxtLink :to="{ path: '/illustrations', query: { untagged: 'true' } }" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-tag" label="Untagged" :value="stats.basicCounts.untaggedCount" color="orange" description="Review untagged items" />
      </NuxtLink>
      <NuxtLink to="/duplicates" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-document-duplicate" label="Duplicate files" :value="stats.basicCounts.duplicateFileCount" color="red" description="Review checksum matches" />
      </NuxtLink>
    </div>

    <div class="grid gap-4 xl:grid-cols-[1fr_360px]">
      <Panel title="Continue organizing" eyebrow="Queue" description="Fast routes into the main cleanup work.">
        <div v-if="stats" class="grid gap-2 md:grid-cols-2">
          <NuxtLink
            v-for="item in actionItems"
            :key="item.label"
            :to="item.to"
            class="flex items-center justify-between rounded-lg border px-4 py-3 transition hover:-translate-y-px hover:shadow-sm"
            style="border-color: var(--app-border); background: var(--app-surface-raised);"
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
            class="flex items-center justify-between rounded-md border border-transparent px-3 py-2 transition hover:border-[var(--app-border)]"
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
          v-else-if="recentError"
          icon="i-heroicons-exclamation-triangle"
          title="Failed to load recent items"
          description="Could not fetch recent illustrations."
        >
          <template #actions>
            <UButton label="Retry" color="primary" size="sm" @click="() => { refreshRecent() }" />
          </template>
        </EmptyState>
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
            <UIcon v-else name="i-heroicons-photo" class="absolute inset-0 m-auto h-6 w-6 opacity-40" style="color: var(--app-muted);" />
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
        <div v-else class="space-y-2">
          <div
            v-if="stats?.fileStats.averageWidth && stats?.fileStats.averageHeight"
            class="flex items-center justify-between rounded-md border px-3 py-2 text-[12px]"
            style="border-color: var(--app-border); background: var(--app-surface-raised);"
          >
            <span style="color: var(--app-muted);">Avg. dimensions</span>
            <span class="font-mono font-semibold" style="color: var(--app-ink);">
              {{ Math.round(stats.fileStats.averageWidth) }} × {{ Math.round(stats.fileStats.averageHeight) }} px
            </span>
          </div>
          <div
            v-for="ext in stats?.fileStats.byExtension.slice(0, 8) ?? []"
            :key="ext.extension"
            class="space-y-1.5 rounded-md px-3 py-2"
            style="background: var(--app-surface-sub);"
          >
            <div class="grid grid-cols-[48px_1fr_auto] items-center gap-3">
              <span class="rounded px-1.5 py-0.5 text-center font-mono text-[11px] font-semibold uppercase" style="background: var(--app-border); color: var(--app-ink-2);">
                {{ ext.extension.replace('.', '') }}
              </span>
              <span class="text-[13px]" style="color: var(--app-ink-2);">{{ ext.count }} files</span>
              <span class="text-[12px] tabular-nums" style="color: var(--app-muted);">{{ formatFileSize(ext.totalSizeBytes) }}</span>
            </div>
            <div class="h-1 w-full overflow-hidden rounded-full" style="background: var(--app-border);">
              <div
                class="h-full rounded-full"
                style="background: var(--app-accent);"
                :style="{ width: `${totalExtensionBytes ? Math.max(4, Math.round((ext.totalSizeBytes / totalExtensionBytes) * 100)) : 0}%` }"
              />
            </div>
          </div>
        </div>
      </Panel>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { StatsDto, IllustrationListItemDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'

const { data: stats, pending, error: statsError, refresh: refreshStats } = useLazyFetch<StatsDto>('/api/stats')

const { data: recentData, pending: recentPending, error: recentError, refresh: refreshRecent } = useLazyFetch<{ items: IllustrationListItemDto[] }>(
  '/api/illustrations',
  { query: { page: 1, pageSize: 8, sortBy: 'createdAt', sortDirection: 'desc' } },
)

const recentItems = computed(() => recentData.value?.items ?? [])
const totalExtensionBytes = computed(() =>
  (stats.value?.fileStats.byExtension ?? []).reduce((sum, item) => sum + item.totalSizeBytes, 0),
)

const actionItems = computed(() => {
  if (!stats.value) return []
  return [
    {
      label: 'Untagged illustrations',
      description: 'Filter untagged items in gallery',
      count: stats.value.basicCounts.untaggedCount,
      to: { path: '/illustrations', query: { untagged: 'true' } },
    },
    {
      label: 'Unattributed illustrations',
      description: 'Filter unattributed items in gallery',
      count: stats.value.basicCounts.unattributedCount,
      to: { path: '/illustrations', query: { unattributed: 'true' } },
    },
    {
      label: 'Missing files',
      description: 'Filter missing records in gallery',
      count: stats.value.basicCounts.missingFileCount,
      to: { path: '/illustrations', query: { hasMissingFiles: 'true' } },
    },
    {
      label: 'Duplicate groups',
      description: 'Review & clean repeated assets',
      count: stats.value.basicCounts.duplicateGroupCount,
      to: '/duplicates',
    },
  ]
})
</script>

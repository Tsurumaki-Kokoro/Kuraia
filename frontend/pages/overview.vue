<template>
  <div class="flat-page">
    <PageHeader
      :title="t('overview.title')"
      :eyebrow="t('overview.eyebrow')"
      :description="t('overview.description')"
    >
      <template #meta>
        <UBadge v-if="stats" variant="soft" color="neutral" :label="t('overview.activeMeta', { count: stats.basicCounts.activeIllustrations.toLocaleString() })" />
      </template>
      <template #actions>
        <UButton to="/illustrations" :label="t('overview.openWorkbench')" icon="i-heroicons-photo" color="primary" />
        <UButton to="/import" :label="t('overview.runImport')" icon="i-heroicons-arrow-up-tray" color="neutral" variant="outline" />
      </template>
    </PageHeader>

    <div
      v-if="initOverview?.hasActiveRun && initOverview.activeRun"
      class="flex flex-wrap items-center justify-between gap-3 rounded-lg border px-4 py-3"
      style="border-color: var(--app-border); background: var(--app-surface-raised);"
    >
      <div class="min-w-0 space-y-0.5">
        <p class="text-sm font-semibold" style="color: var(--app-ink);">
          {{ t('import.init.bannerTitle') }}
        </p>
        <p class="text-xs tabular-nums" style="color: var(--app-muted);">
          {{
            t('import.init.bannerDesc', {
              status: t(`import.init.statuses.${initOverview.activeRun.status}`),
              onnxDone: initOverview.activeRun.autoTag.succeeded + initOverview.activeRun.autoTag.skipped + initOverview.activeRun.autoTag.failed,
              onnxTotal: initOverview.activeRun.autoTag.total,
              pixivDone: initOverview.activeRun.pixiv.succeeded + initOverview.activeRun.pixiv.skipped + initOverview.activeRun.pixiv.failed,
              pixivTotal: initOverview.activeRun.pixiv.total,
            })
          }}
        </p>
      </div>
      <UButton
        to="/import"
        :label="t('import.init.openImportCenter')"
        icon="i-heroicons-arrow-right"
        trailing
        color="primary"
        variant="soft"
        size="sm"
      />
    </div>

    <div v-if="pending" class="grid gap-3 md:grid-cols-3 xl:grid-cols-5">
      <USkeleton v-for="n in 5" :key="n" class="h-28 rounded-lg" />
    </div>
    <EmptyState
      v-else-if="statsError"
      icon="i-heroicons-exclamation-triangle"
      :title="t('overview.failedTitle')"
      :description="t('overview.failedDesc')"
    >
      <template #actions>
        <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="() => { refreshStats(); refreshRecent() }" />
      </template>
    </EmptyState>
    <div v-else-if="stats" class="grid gap-3 md:grid-cols-3 xl:grid-cols-5">
      <NuxtLink to="/illustrations" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-photo" :label="t('overview.stats.active')" :value="stats.basicCounts.activeIllustrations" color="green" :description="t('overview.stats.activeDesc')" />
      </NuxtLink>
      <NuxtLink to="/storage" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-document" :label="t('overview.stats.files')" :value="stats.basicCounts.totalFiles" color="blue" :description="t('overview.stats.filesDesc')" />
      </NuxtLink>
      <NuxtLink :to="{ path: '/illustrations', query: { isFavorite: 'true' } }" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-star" :label="t('overview.stats.favorites')" :value="stats.basicCounts.favoriteCount" color="amber" :description="t('overview.stats.favoritesDesc')" />
      </NuxtLink>
      <NuxtLink :to="{ path: '/illustrations', query: { untagged: 'true' } }" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-tag" :label="t('overview.stats.untagged')" :value="stats.basicCounts.untaggedCount" color="orange" :description="t('overview.stats.untaggedDesc')" />
      </NuxtLink>
      <NuxtLink to="/duplicates" class="block transition hover:-translate-y-px">
        <StatCard icon="i-heroicons-document-duplicate" :label="t('overview.stats.duplicates')" :value="stats.basicCounts.duplicateFileCount" color="red" :description="t('overview.stats.duplicatesDesc')" />
      </NuxtLink>
    </div>

    <div class="grid items-start gap-4 xl:grid-cols-[1fr_360px]">
      <div class="min-w-0 space-y-4">
        <Panel :title="t('overview.queue.title')" :eyebrow="t('overview.queue.eyebrow')" :description="t('overview.queue.description')">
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
          <div v-else-if="pending" class="grid gap-2 md:grid-cols-2">
            <USkeleton v-for="n in 4" :key="n" class="h-16 rounded-lg" />
          </div>
          <div v-else class="surface-inset px-4 py-3 text-xs" style="color: var(--app-muted);">
            {{ t('overview.failedDesc') }}
          </div>
        </Panel>

        <Panel :title="t('overview.recent.title')" :eyebrow="t('overview.recent.eyebrow')">
          <template #actions>
            <UButton to="/illustrations" :label="t('overview.recent.viewAll')" color="neutral" variant="ghost" trailing-icon="i-heroicons-arrow-right" />
          </template>
          <div v-if="recentPending" class="grid grid-cols-3 gap-2 md:grid-cols-6 xl:grid-cols-8">
            <USkeleton v-for="n in 8" :key="n" class="aspect-square rounded-lg" />
          </div>
          <EmptyState
            v-else-if="recentError"
            icon="i-heroicons-exclamation-triangle"
            :title="t('overview.recent.failedTitle')"
            :description="t('overview.recent.failedDesc')"
          >
            <template #actions>
              <UButton :label="t('common.retry')" color="primary" size="sm" @click="() => { refreshRecent() }" />
            </template>
          </EmptyState>
          <EmptyState
            v-else-if="!recentItems.length"
            icon="i-heroicons-photo"
            :title="t('overview.recent.emptyTitle')"
            :description="t('overview.recent.emptyDesc')"
          >
            <template #actions>
              <UButton to="/import" :label="t('overview.runImport')" icon="i-heroicons-arrow-up-tray" color="primary" size="sm" />
            </template>
          </EmptyState>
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

        <Panel :title="t('overview.storageMix.title')" :eyebrow="t('overview.storageMix.eyebrow')">
          <template #actions>
            <UButton to="/storage" :label="t('overview.storageMix.details')" color="neutral" variant="ghost" trailing-icon="i-heroicons-arrow-right" />
          </template>
          <div v-if="pending" class="grid gap-2 sm:grid-cols-2">
            <USkeleton v-for="n in 4" :key="n" class="h-12 rounded-lg" />
          </div>
          <div v-else class="space-y-2">
            <div
              v-if="stats?.fileStats.averageWidth && stats?.fileStats.averageHeight"
              class="flex items-center justify-between rounded-md border px-3 py-2 text-[12px]"
              style="border-color: var(--app-border); background: var(--app-surface-raised);"
            >
              <span style="color: var(--app-muted);">{{ t('overview.storageMix.avgDimensions') }}</span>
              <span class="font-mono font-semibold" style="color: var(--app-ink);">
                {{ Math.round(stats.fileStats.averageWidth) }} × {{ Math.round(stats.fileStats.averageHeight) }} px
              </span>
            </div>
            <div
              v-if="!(stats?.fileStats.byExtension?.length)"
              class="surface-inset px-3 py-4 text-center text-xs"
              style="color: var(--app-muted);"
            >
              {{ t('overview.recent.emptyTitle') }}
            </div>
            <div v-else class="grid gap-2 sm:grid-cols-2">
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
                  <span class="text-[13px]" style="color: var(--app-ink-2);">{{ t('overview.storageMix.filesCount', { count: ext.count }) }}</span>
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
          </div>
        </Panel>
      </div>

      <Panel class="min-w-0" :title="t('overview.topTags.title')" :eyebrow="t('overview.topTags.eyebrow')">
        <template #actions>
          <UButton to="/tags" :label="t('overview.topTags.manage')" color="neutral" variant="ghost" trailing-icon="i-heroicons-arrow-right" />
        </template>
        <div v-if="pending" class="space-y-1.5">
          <USkeleton v-for="n in 8" :key="n" class="h-9 rounded-lg" />
        </div>
        <div v-else class="space-y-2">
          <div class="flex flex-wrap items-center justify-between gap-2 pb-1">
            <CommonTagSourceSwitcher compact />
          </div>
          <div
            v-if="noSourcesVisible"
            class="flex flex-wrap items-center justify-between gap-2 rounded-lg border px-3 py-2 text-xs"
            style="border-color: var(--app-border); background: var(--app-surface-sub); color: var(--app-muted);"
          >
            <span>{{ t('overview.topTags.emptyFiltered') }}</span>
            <button type="button" class="font-semibold hover:underline" style="color: var(--app-accent);" @click="showAllSources">
              {{ t('tagSources.showAll') }}
            </button>
          </div>
          <div v-else-if="!displayedTopTags.length" class="rounded-lg border px-3 py-3 text-center text-xs" style="border-color: var(--app-border); color: var(--app-muted);">
            {{ t('overview.topTags.emptyFiltered') }}
          </div>
          <div v-else class="max-h-[560px] space-y-1 overflow-y-auto pr-1">
            <NuxtLink
              v-for="tag in displayedTopTags"
              :key="tag.id"
              :to="{ path: '/illustrations', query: { tagIds: [tag.id] } }"
              class="flex items-center justify-between gap-2 rounded-md border border-transparent px-3 py-2 transition hover:border-[var(--app-border)]"
              style="background: var(--app-surface-sub);"
            >
              <span class="min-w-0">
                <span class="block truncate text-[13px] font-medium" style="color: var(--app-ink);">
                  {{ formatTagDisplayName(tag, locale, prefs.tagDisplayFormat) }}
                </span>
                <span class="mt-0.5 flex flex-wrap items-center gap-1 text-[11px]" style="color: var(--app-muted);">
                  <span>{{ tag.category || t('overview.topTags.uncategorized') }}</span>
                  <span
                    v-if="tag.manualUsageCount > 0 && visibleSources.manual"
                    class="rounded px-1 py-0 text-[10px] font-semibold tag-chip-manual"
                  >
                    {{ t('tagSources.manual') }}
                  </span>
                  <span
                    v-if="tag.pixivUsageCount > 0 && visibleSources.pixiv"
                    class="rounded px-1 py-0 text-[10px] font-semibold tag-chip-pixiv"
                  >
                    {{ t('tagSources.pixiv') }}
                  </span>
                  <span
                    v-if="tag.aiUsageCount > 0 && visibleSources.ai"
                    class="rounded px-1 py-0 text-[10px] font-semibold tag-chip-ai"
                  >
                    {{ t('tagSources.ai') }}
                  </span>
                </span>
              </span>
              <span class="shrink-0 text-[13px] font-semibold tabular-nums" style="color: var(--app-ink-2);">{{ tag.usageCount }}</span>
            </NuxtLink>
          </div>
        </div>
      </Panel>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { StatsDto, IllustrationListItemDto, InitializationOverviewDto, TagUsageDto } from '~/types/api'
import { formatFileSize } from '~/utils/format'
import { formatTagDisplayName } from '~/utils/tagDisplay'

const { t, locale } = useI18n()
const { visibleSources, visibleSourceList, allSourcesVisible, noSourcesVisible, showAllSources } = useTagDisplayPrefs()
const { prefs } = useUserPrefs()

const { data: stats, pending, error: statsError, refresh: refreshStats } = useLazyFetch<StatsDto>('/api/stats')
const { data: initOverview } = useLazyFetch<InitializationOverviewDto>('/api/initialization/overview')

const { data: recentData, pending: recentPending, error: recentError, refresh: refreshRecent } = useLazyFetch<{ items: IllustrationListItemDto[] }>(
  '/api/illustrations',
  { query: { page: 1, pageSize: 8, sortBy: 'createdAt', sortDirection: 'desc' } },
)

const displayedTopTags = computed<TagUsageDto[]>(() => {
  if (!stats.value || noSourcesVisible.value) return []
  if (allSourcesVisible.value) return stats.value.topTags

  const bySource = stats.value.topTagsBySource ?? {}
  if (visibleSourceList.value.length === 1) {
    const onlySource = visibleSourceList.value[0]!
    return bySource[onlySource] ?? []
  }

  const merged = new Map<string, TagUsageDto>()
  for (const src of visibleSourceList.value) {
    for (const tag of bySource[src] ?? []) {
      const existing = merged.get(tag.id)
      if (existing) {
        existing.usageCount += tag.usageCount
      } else {
        merged.set(tag.id, { ...tag })
      }
    }
  }

  return Array.from(merged.values())
    .sort((a, b) => b.usageCount - a.usageCount || a.name.localeCompare(b.name))
    .slice(0, 20)
})

const recentItems = computed(() => recentData.value?.items ?? [])
const totalExtensionBytes = computed(() =>
  (stats.value?.fileStats.byExtension ?? []).reduce((sum, item) => sum + item.totalSizeBytes, 0),
)

const actionItems = computed(() => {
  if (!stats.value) return []
  return [
    {
      label: t('overview.queue.untagged'),
      description: t('overview.queue.untaggedDesc'),
      count: stats.value.basicCounts.untaggedCount,
      to: { path: '/illustrations', query: { untagged: 'true' } },
    },
    {
      label: t('overview.queue.unattributed'),
      description: t('overview.queue.unattributedDesc'),
      count: stats.value.basicCounts.unattributedCount,
      to: { path: '/illustrations', query: { unattributed: 'true' } },
    },
    {
      label: t('overview.queue.missing'),
      description: t('overview.queue.missingDesc'),
      count: stats.value.basicCounts.missingFileCount,
      to: { path: '/illustrations', query: { hasMissingFiles: 'true' } },
    },
    {
      label: t('overview.queue.duplicates'),
      description: t('overview.queue.duplicatesDesc'),
      count: stats.value.basicCounts.duplicateGroupCount,
      to: '/duplicates',
    },
  ]
})
</script>

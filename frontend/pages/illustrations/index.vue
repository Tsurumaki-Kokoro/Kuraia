<template>
  <div class="gallery-page" :class="selectedIds.length ? 'pb-24' : ''">
    <section class="gallery-toolbar">
      <div class="gallery-scope">
        <USelect v-model="selectedSource" :items="sourceOptions" class="w-full sm:w-36" />
        <button
          type="button"
          class="tool-button"
          :title="t('gallery.jumpToDate')"
          @click="timeNavOpen = true"
        >
          <UIcon name="i-heroicons-calendar-days" class="h-4 w-4" />
          <span>{{ currentMonthLabel }}</span>
        </button>
      </div>

      <UInput
        v-model="searchInput"
        class="gallery-search"
        icon="i-heroicons-magnifying-glass"
        :placeholder="t('gallery.searchPlaceholder')"
      />

      <div class="gallery-actions">
        <div class="segmented-control">
          <button
            v-for="mode in viewModes"
            :key="mode.value"
            type="button"
            :class="viewMode === mode.value ? 'segmented-control-on' : ''"
            :aria-pressed="viewMode === mode.value"
            @click="viewMode = mode.value"
          >
            <UIcon :name="mode.icon" class="h-4 w-4" />
            <span class="hidden sm:inline">{{ mode.label }}</span>
          </button>
        </div>

        <div class="segmented-control segmented-control-icons">
          <button
            type="button"
            :class="density === 'comfortable' ? 'segmented-control-on' : ''"
            :aria-pressed="density === 'comfortable'"
            :aria-label="t('gallery.densityComfortable')"
            @click="density = 'comfortable'"
          >
            <UIcon name="i-heroicons-squares-2x2" class="h-4 w-4" />
          </button>
          <button
            type="button"
            :class="density === 'dense' ? 'segmented-control-on' : ''"
            :aria-pressed="density === 'dense'"
            :aria-label="t('gallery.densityDense')"
            @click="density = 'dense'"
          >
            <UIcon name="i-heroicons-view-columns" class="h-4 w-4" />
          </button>
        </div>

        <button
          type="button"
          class="tool-button"
          :class="cleanMode ? 'tool-button-on' : ''"
          :aria-pressed="cleanMode"
          :title="t('gallery.cleanTitle')"
          @click="cleanMode = !cleanMode"
        >
          <UIcon :name="cleanMode ? 'i-heroicons-eye-slash' : 'i-heroicons-eye'" class="h-4 w-4" />
          <span class="hidden md:inline">{{ t('gallery.clean') }}</span>
        </button>

        <UButton
          v-if="selectedIds.length"
          icon="i-heroicons-x-mark"
          :label="t('gallery.deselectAllCount', { count: selectedIds.length })"
          color="neutral"
          variant="soft"
          size="sm"
          @click="clearSelection"
        />

        <UButton
          icon="i-heroicons-adjustments-horizontal"
          class="gallery-icon-button"
          color="neutral"
          variant="ghost"
          :aria-label="t('gallery.filters')"
          :title="t('gallery.filters')"
          @click="() => { filtersOpen = true }"
        >
          <template v-if="activeFilterCount" #trailing>
            <span class="gallery-action-dot">{{ activeFilterCount }}</span>
          </template>
        </UButton>

        <UButton
          icon="i-heroicons-arrow-path"
          class="gallery-icon-button"
          color="neutral"
          variant="ghost"
          :aria-label="t('common.refresh')"
          :title="t('common.refresh')"
          :loading="initialPending || loadingOlder || loadingNewer || indexPending"
          @click="refreshAll"
        />
      </div>
    </section>

    <div class="gallery-quick-filters">
      <button
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': showFavorites }"
        :aria-pressed="showFavorites"
        @click="showFavorites = !showFavorites"
      >
        <UIcon :name="showFavorites ? 'i-heroicons-star-solid' : 'i-heroicons-star'" class="h-3.5 w-3.5" />
        <span>{{ t('gallery.quick.favorites') }}</span>
      </button>

      <span class="quick-pill-divider" />

      <button
        v-for="opt in orientationOptions"
        :key="opt.value"
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': selectedOrientation === opt.value }"
        :aria-pressed="selectedOrientation === opt.value"
        @click="toggleOrientation(opt.value)"
      >
        <UIcon :name="opt.icon" class="h-3.5 w-3.5" />
        <span>{{ opt.label }}</span>
      </button>

      <span class="quick-pill-divider" />

      <button
        v-for="preset in resolutionPresets"
        :key="preset.value"
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': selectedResolution === preset.value }"
        :aria-pressed="selectedResolution === preset.value"
        @click="toggleResolution(preset.value)"
      >
        <span>{{ preset.label }}</span>
      </button>

      <span class="quick-pill-divider" />

      <button
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': showUntagged }"
        :aria-pressed="showUntagged"
        @click="showUntagged = !showUntagged"
      >
        <UIcon name="i-heroicons-tag" class="h-3.5 w-3.5" />
        <span>{{ t('gallery.quick.untagged') }}</span>
      </button>

      <button
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': showMultiFile }"
        :aria-pressed="showMultiFile"
        @click="showMultiFile = !showMultiFile"
      >
        <UIcon name="i-heroicons-square-2-stack" class="h-3.5 w-3.5" />
        <span>{{ t('gallery.quick.multiFile') }}</span>
      </button>
    </div>

    <div v-if="activeFilterCount" class="gallery-filter-strip">
      <button v-if="search" type="button" class="filter-chip" @click="search = ''; searchInput = ''">
        "{{ search }}" <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="selectedSource !== allSourcesValue" type="button" class="filter-chip" @click="selectedSource = allSourcesValue">
        {{ selectedSource }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="selectedOrientation" type="button" class="filter-chip" @click="selectedOrientation = ''">
        {{ orientationLabel(selectedOrientation) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="selectedResolution" type="button" class="filter-chip" @click="selectedResolution = ''">
        {{ resolutionLabel(selectedResolution) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="minWidth" type="button" class="filter-chip" @click="minWidth = undefined; minWidthInput = ''">
        {{ t('gallery.chips.widthMin', { px: minWidth }) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="minHeight" type="button" class="filter-chip" @click="minHeight = undefined; minHeightInput = ''">
        {{ t('gallery.chips.heightMin', { px: minHeight }) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-for="ext in selectedExtensions" :key="ext" type="button" class="filter-chip" @click="toggleExtension(ext)">
        .{{ ext }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="selectedCategory !== allCategoriesValue" type="button" class="filter-chip" @click="selectedCategory = allCategoriesValue">
        {{ t('gallery.chips.category', { name: selectedCategory }) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-for="tagId in selectedTags" :key="`inc-${tagId}`" type="button" class="filter-chip" @click="removeTag(tagId)">
        {{ tagLabel(tagId) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-for="tagId in excludedTags" :key="`exc-${tagId}`" type="button" class="filter-chip" @click="removeExcludedTag(tagId)">
        -{{ tagLabel(tagId) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-for="authorId in selectedAuthors" :key="authorId" type="button" class="filter-chip" @click="removeAuthor(authorId)">
        {{ authorLabel(authorId) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" />
      </button>
      <button v-if="showFavorites" type="button" class="filter-chip" @click="showFavorites = false">{{ t('gallery.quick.favorites') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="showUntagged" type="button" class="filter-chip" @click="showUntagged = false">{{ t('gallery.quick.untagged') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="showNotAutoTagged" type="button" class="filter-chip" @click="showNotAutoTagged = false">{{ t('gallery.chips.notAutoTagged') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="selectedRating" type="button" class="filter-chip" @click="selectedRating = ''">{{ ratingLabel(selectedRating) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="selectedPixivSyncStatus" type="button" class="filter-chip" @click="selectedPixivSyncStatus = ''">{{ pixivSyncLabel(selectedPixivSyncStatus) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="selectedTagSource" type="button" class="filter-chip" @click="selectedTagSource = ''">{{ t('gallery.chips.tagSource', { source: tagSourceLabel(selectedTagSource) }) }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="showUnattributed" type="button" class="filter-chip" @click="showUnattributed = false">{{ t('gallery.chips.unattributed') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="showMultiFile" type="button" class="filter-chip" @click="showMultiFile = false">{{ t('gallery.quick.multiFile') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="showMissing" type="button" class="filter-chip" @click="showMissing = false">{{ t('gallery.chips.missing') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button v-if="showDuplicates" type="button" class="filter-chip" @click="showDuplicates = false">{{ t('gallery.chips.duplicates') }} <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5 shrink-0 opacity-70" aria-hidden="true" /></button>
      <button type="button" class="text-[12px] underline" style="color: var(--app-muted);" @click="clearFilters">{{ t('common.clearAll') }}</button>
    </div>

    <div class="gallery-layout">
      <main class="gallery-main">
        <div v-if="memoryCards.length" class="memory-strip flat-scroll">
          <button
            v-for="memory in memoryCards"
            :key="`${memory.year}-${memory.date}`"
            type="button"
            class="memory-card"
            @click="jumpToMemory(memory)"
          >
            <span class="memory-card-cover">
              <img
                :src="`/api/images/${memory.coverFileIds[0]}/thumbnail`"
                alt=""
                loading="lazy"
              >
            </span>
            <span class="memory-card-text">
              <strong>{{ memoryLabel(memory) }}</strong>
              <small>{{ t('gallery.memoryCount', { count: memory.count }) }}</small>
            </span>
          </button>
        </div>

        <div v-if="hasNewerTimeline && !initialPending" class="gallery-history-bar">
          <div class="flex items-center gap-2 text-xs" style="color: var(--app-muted);">
            <UIcon name="i-heroicons-clock" class="h-4 w-4 shrink-0" />
            <span>{{ t('gallery.viewingHistoryNotice') }}</span>
          </div>
          <div class="flex items-center gap-2">
            <UButton
              size="xs"
              color="neutral"
              variant="outline"
              icon="i-heroicons-arrow-up"
              :loading="loadingNewer"
              :label="loadingNewer ? t('gallery.loadingNewer') : t('gallery.loadNewer')"
              @click="loadNewerTimeline"
            />
            <UButton
              size="xs"
              color="primary"
              variant="soft"
              icon="i-heroicons-arrow-uturn-up"
              :label="t('gallery.backToLatest')"
              @click="backToLatest"
            />
          </div>
        </div>

        <div v-if="initialPending" class="space-y-5">
          <USkeleton v-for="n in 4" :key="n" class="h-52 rounded-lg" />
        </div>

        <EmptyState
          v-else-if="timelineError && !timelineDays.length"
          icon="i-heroicons-exclamation-triangle"
          :title="t('overview.failedTitle')"
          :description="timelineError"
        >
          <template #actions>
            <UButton :label="t('common.retry')" icon="i-heroicons-arrow-path" color="primary" @click="refreshAll" />
          </template>
        </EmptyState>

        <EmptyState
          v-else-if="!timelineDays.length"
          icon="i-heroicons-photo"
          :title="t('gallery.empty.title')"
          :description="t('gallery.empty.description')"
        >
          <template #actions>
            <UButton :label="t('gallery.empty.jumpDate')" color="neutral" variant="outline" @click="() => { timeNavOpen = true }" />
            <UButton :label="t('common.clearAll')" color="primary" @click="clearFilters" />
          </template>
        </EmptyState>

        <VirtualGalleryGrid
          v-else
          ref="virtualGridRef"
          :view-mode="viewMode"
          :month-groups="timelineMonthGroups"
          :all-items="allItems"
          :density="density"
          :clean-mode="cleanMode"
          :selected-ids="selectedSet"
          :duplicate-ids="duplicateIds"
          @open="openQuickView"
          @toggle-select="(item: IllustrationTimelineItemDto, event?: MouseEvent) => toggleSelected(item.id, event)"
          @toggle-favorite="toggleFavorite"
          @filter-tag="addTagFilter"
          @active-month-change="onActiveMonthChange"
          @near-top="onGridNearTop"
          @near-bottom="onGridNearBottom"
        />

        <div class="gallery-load-sentinel">
          <div v-if="loadingOlder" class="flex items-center justify-center gap-2 text-sm" style="color: var(--app-muted);">
            <UIcon name="i-heroicons-arrow-path" class="h-4 w-4 animate-spin" />
            {{ t('gallery.loadingEarlier') }}
          </div>
          <UButton
            v-else-if="hasOlderTimeline"
            :label="t('gallery.loadEarlier')"
            color="neutral"
            variant="outline"
            icon="i-heroicons-arrow-down"
            @click="loadOlderTimeline"
          />
          <p v-else-if="timelineDays.length" class="text-center text-xs font-semibold uppercase tracking-[0.18em]" style="color: var(--app-muted);">
            {{ t('gallery.endOfLibrary') }}
          </p>
          <p v-if="timelineError" class="mt-2 text-center text-sm text-danger">
            {{ timelineError }}
          </p>
        </div>
      </main>

      <GalleryTimelineRail
        :years="timelineIndex?.years ?? []"
        :active-year="activeTimelineYear"
        :active-month-key="activeTimelineMonth"
        :loaded-month-keys="loadedMonthKeys"
        @jump="jumpToMonth"
      />
    </div>

    <GallerySelectionBar
      v-model:bulk-tag-ids="bulkTagIds"
      v-model:bulk-author-ids="bulkAuthorIds"
      :selected-count="selectedIds.length"
      :bulk-busy="bulkBusy"
      :tag-options="tagOptions"
      :author-options="authorOptions"
      @clear="clearSelection"
      @bulk="runBulk"
      @auto-tag="runAutoTagBulk"
      @pixiv-sync="runPixivSyncBulk"
    />

    <GalleryFilterDrawer
      v-model:open="filtersOpen"
      v-model:selected-orientation="selectedOrientation"
      v-model:selected-resolution="selectedResolution"
      v-model:selected-rating="selectedRating"
      v-model:selected-pixiv-sync-status="selectedPixivSyncStatus"
      v-model:selected-tag-source="selectedTagSource"
      v-model:min-width-input="minWidthInput"
      v-model:min-height-input="minHeightInput"
      v-model:selected-tags="selectedTags"
      v-model:excluded-tags="excludedTags"
      v-model:tag-match-mode="tagMatchMode"
      v-model:selected-category="selectedCategory"
      v-model:selected-authors="selectedAuthors"
      v-model:include-tag-search="includeTagSearch"
      v-model:exclude-tag-search="excludeTagSearch"
      v-model:author-search="authorSearch"
      v-model:show-favorites="showFavorites"
      v-model:show-untagged="showUntagged"
      v-model:show-not-auto-tagged="showNotAutoTagged"
      v-model:show-unattributed="showUnattributed"
      v-model:show-multi-file="showMultiFile"
      v-model:show-missing="showMissing"
      v-model:show-duplicates="showDuplicates"
      :orientation-options="orientationOptions"
      :resolution-presets="resolutionPresets"
      :rating-options="ratingOptions"
      :pixiv-sync-status-options="pixivSyncStatusOptions"
      :tag-source-options="tagSourceOptions"
      :extension-options="extensionOptions"
      :category-options="categoryOptions"
      :include-tag-options="includeTagOptions"
      :exclude-tag-options="excludeTagOptions"
      :author-picker-options="authorPickerOptions"
      :resolve-tag-option="resolveTagPickerOption"
      :resolve-author-option="resolveAuthorPickerOption"
      :include-tag-loading="includeTagPending"
      :exclude-tag-loading="excludeTagPending"
      :author-loading="authorPending"
      :selected-extensions="selectedExtensions"
      @toggle-orientation="toggleOrientation"
      @toggle-resolution="toggleResolution"
      @toggle-rating="toggleRating"
      @toggle-pixiv-sync-status="togglePixivSyncStatus"
      @toggle-tag-source="toggleTagSource"
      @toggle-extension="toggleExtension"
      @clear="clearFilters"
    />

    <GalleryTimeNavDrawer
      v-model:open="timeNavOpen"
      :years="timelineIndex?.years ?? []"
      :active-month-key="activeTimelineMonth"
      @jump="jumpToMonth"
    />

    <QuickView
      v-model:open="quickViewOpen"
      :item-ids="allItemIds"
      :current-index="quickViewIndex"
      :tag-options="tagOptions"
      :author-options="authorOptions"
      @navigate="quickViewIndex = $event"
      @changed="refreshAll"
      @trashed="handleTrashed"
      @filter-tag="addTagFilter"
    />
  </div>
</template>

<script setup lang="ts">
import type {
  BulkIllustrationAction,
  BulkIllustrationRequest,
  BulkIllustrationResult,
  IllustrationTimelineDayDto,
  IllustrationTimelineIndexDto,
  IllustrationTimelineItemDto,
  IllustrationTimelineMemoryDto,
  IllustrationTimelineWindowDto,
} from '~/types/api'
import type VirtualGalleryGrid from '~/components/illustration/VirtualGalleryGrid.vue'
import { getIntlLocale } from '~/utils/format'
import { buildQuery } from '~/utils/query'

interface TimelineMonthGroup {
  key: string
  year: number
  month: number
  label: string
  days: IllustrationTimelineDayDto[]
}

interface TimelineKeysetCursor {
  createdAt: string
  id: string
}

const TIMELINE_BATCH_LIMIT = 120

const toast = useToast()
const { t, locale } = useI18n()
const { put, post } = useApi()
const { refreshActiveJobs } = useActiveJobs()
const now = new Date()

const filtersOpen = ref(false)
const timeNavOpen = ref(false)
const selectedIds = ref<string[]>([])
const lastSelectedId = ref<string | null>(null)
const bulkTagIds = ref<string[]>([])
const bulkAuthorIds = ref<string[]>([])
const bulkBusy = ref(false)
const quickViewOpen = ref(false)
const quickViewIndex = ref(0)
const timelineDays = ref<IllustrationTimelineDayDto[]>([])
const duplicateGroupsMap = ref<Record<string, string[]>>({})
const initialPending = ref(false)
const loadingOlder = ref(false)
const loadingNewer = ref(false)
const timelineError = ref<string | null>(null)
const hasOlderTimeline = ref(false)
const hasNewerTimeline = ref(false)
const olderCursor = ref<TimelineKeysetCursor | null>(null)
const newerCursor = ref<TimelineKeysetCursor | null>(null)
const activeTimelineMonth = ref('')
const virtualGridRef = ref<InstanceType<typeof VirtualGalleryGrid> | null>(null)
let timelineLoadGeneration = 0
let isAnchoringScroll = false
let resetCooldownUntil = 0

const {
  allSourcesValue,
  allCategoriesValue,
  extensionOptions,
  cursor,
  cursorYear,
  cursorMonth,
  routeHasCursor,
  viewMode,
  density,
  cleanMode,
  searchInput,
  search,
  selectedSource,
  selectedCategory,
  selectedTags,
  excludedTags,
  tagMatchMode,
  selectedAuthors,
  selectedOrientation,
  selectedResolution,
  minWidthInput,
  minHeightInput,
  minWidth,
  minHeight,
  selectedExtensions,
  showFavorites,
  showUntagged,
  showNotAutoTagged,
  showUnattributed,
  showMultiFile,
  showMissing,
  showDuplicates,
  selectedRating,
  selectedPixivSyncStatus,
  selectedTagSource,
  includeTagSearch,
  excludeTagSearch,
  authorSearch,
  includeTagPending,
  excludeTagPending,
  authorPending,
  orientationOptions,
  resolutionPresets,
  ratingOptions,
  pixivSyncStatusOptions,
  tagSourceOptions,
  sourceOptions,
  categoryOptions,
  includeTagOptions,
  excludeTagOptions,
  authorPickerOptions,
  tagOptions,
  authorOptions,
  resolveTagPickerOption,
  resolveAuthorPickerOption,
  activeFilterCount,
  filterParams,
  tagLabel,
  authorLabel,
  orientationLabel,
  resolutionLabel,
  ratingLabel,
  pixivSyncLabel,
  tagSourceLabel,
  toggleOrientation,
  toggleResolution,
  toggleRating,
  togglePixivSyncStatus,
  toggleTagSource,
  toggleExtension,
  addTagFilter,
  removeTag,
  removeExcludedTag,
  removeAuthor,
  clearFilters,
  scheduleRouteReplace,
} = useGalleryFilters({
  onFilterChanged: () => {
    selectedIds.value = []
    void resetTimelineWindow({ year: cursorYear.value, month: cursorMonth.value })
  },
  onCursorResetNeeded: (cursorTarget) => {
    if (timelineDays.value.length) {
      void resetTimelineWindow(cursorTarget)
    }
  },
})

const timelineIndexUrl = computed(() => `/api/illustrations/timeline/index${buildQuery(filterParams.value)}`)

const { data: timelineIndex, pending: indexPending, refresh: refreshIndex } = useLazyFetch<IllustrationTimelineIndexDto>(timelineIndexUrl, {
  watch: [timelineIndexUrl],
})

const allItems = computed(() => timelineDays.value.flatMap(day => day.list))
const allItemIds = computed(() => allItems.value.map(item => item.id))
const selectedSet = computed(() => new Set(selectedIds.value))
const memoryCards = computed(() => timelineIndex.value?.memories.filter(memory => memory.coverFileIds.length) ?? [])
const duplicateIds = computed(() => {
  const groups = Object.values(duplicateGroupsMap.value)
  return new Set(groups.filter(ids => ids.length > 1).flat())
})
const timelineMonthGroups = computed<TimelineMonthGroup[]>(() => {
  const groups = new Map<string, TimelineMonthGroup>()
  for (const day of timelineDays.value) {
    const { year, month } = parseDayParts(day.day)
    const key = monthKey(year, month)
    if (!groups.has(key)) {
      groups.set(key, {
        key,
        year,
        month,
        label: formatTimelineMonth(year, month),
        days: [],
      })
    }
    groups.get(key)!.days.push(day)
  }
  return Array.from(groups.values())
})
const loadedMonthKeys = computed(() => new Set(timelineMonthGroups.value.map(group => group.key)))
const activeTimelineYear = computed(() => parseMonthKey(activeTimelineMonth.value)?.year)

const currentMonthLabel = computed(() =>
  activeTimelineMonth.value
    ? formatTimelineMonth(parseMonthKey(activeTimelineMonth.value)!.year, parseMonthKey(activeTimelineMonth.value)!.month)
    : new Intl.DateTimeFormat(getIntlLocale(locale.value), { month: 'long', year: 'numeric' }).format(cursor.value),
)

const viewModes = computed(() => [
  { value: 'timeline' as const, label: t('gallery.viewModes.timeline'), icon: 'i-heroicons-calendar-days' },
  { value: 'mosaic' as const, label: t('gallery.viewModes.mosaic'), icon: 'i-heroicons-squares-2x2' },
])

function memoryLabel(memory: IllustrationTimelineMemoryDto) {
  const yearsAgo = now.getFullYear() - memory.year
  if (yearsAgo > 0) {
    return t('gallery.yearsAgo', { count: yearsAgo }, yearsAgo)
  }
  return memory.label
}

async function jumpToMonth(year: number, month: number) {
  if (!month) return
  const key = monthKey(year, month)
  setActiveTimelineMonth(key)

  if (loadedMonthKeys.value.has(key)) {
    await nextTick()
    virtualGridRef.value?.scrollToMonth(key)
    return
  }

  await resetTimelineWindow({ year, month })
  await nextTick()
  const scrollEl = virtualGridRef.value?.getScrollContainer() ?? document.getElementById('app-scroll-container')
  if (scrollEl) {
    scrollEl.scrollTo({ top: 0, behavior: 'auto' })
  }
}

async function backToLatest() {
  await resetTimelineWindow(undefined)
  await nextTick()
  const scrollEl = virtualGridRef.value?.getScrollContainer() ?? document.getElementById('app-scroll-container')
  if (scrollEl) {
    scrollEl.scrollTo({ top: 0, behavior: 'smooth' })
  }
}

function jumpToMemory(memory: IllustrationTimelineMemoryDto) {
  const date = new Date(memory.date)
  void jumpToMonth(memory.year, Number.isFinite(date.getMonth()) ? date.getMonth() + 1 : 1)
}

function formatTimelineDay(day: string) {
  return formatDateShort(day)
}

function formatTimelineMonth(year: number, month: number) {
  return new Intl.DateTimeFormat(getIntlLocale(locale.value), { month: 'long', year: 'numeric' }).format(new Date(year, month - 1, 1))
}

function monthKey(year: number, month: number) {
  return `${year}-${String(month).padStart(2, '0')}`
}

function parseMonthKey(key: string) {
  const [yearPart, monthPart] = key.split('-')
  const year = Number(yearPart)
  const month = Number(monthPart)
  return Number.isFinite(year) && Number.isFinite(month)
    ? { year, month }
    : null
}

function parseDayParts(day: string) {
  const [yearPart, monthPart] = day.split('-')
  return {
    year: Number(yearPart),
    month: Number(monthPart),
  }
}

function toggleSelected(id: string, event?: MouseEvent) {
  if (event?.shiftKey && lastSelectedId.value && lastSelectedId.value !== id) {
    const ids = allItemIds.value
    const startIdx = ids.indexOf(lastSelectedId.value)
    const endIdx = ids.indexOf(id)
    if (startIdx !== -1 && endIdx !== -1) {
      const [from, to] = startIdx < endIdx ? [startIdx, endIdx] : [endIdx, startIdx]
      const rangeIds = ids.slice(from, to + 1)
      selectedIds.value = Array.from(new Set([...selectedIds.value, ...rangeIds]))
      lastSelectedId.value = id
      return
    }
  }

  selectedIds.value = selectedSet.value.has(id)
    ? selectedIds.value.filter(item => item !== id)
    : [...selectedIds.value, id]
  lastSelectedId.value = id
}

function clearSelection() {
  selectedIds.value = []
  lastSelectedId.value = null
}

function openQuickView(item: IllustrationTimelineItemDto) {
  const index = allItemIds.value.indexOf(item.id)
  quickViewIndex.value = index >= 0 ? index : 0
  quickViewOpen.value = true
}

async function toggleFavorite(item: IllustrationTimelineItemDto) {
  await put(`/api/illustrations/${item.id}`, { isFavorite: !item.isFavorite })
  item.isFavorite = !item.isFavorite
  await refreshAll()
}

async function runBulk(action: BulkIllustrationAction) {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    const body: BulkIllustrationRequest = {
      illustrationIds: selectedIds.value,
      action,
      tagIds: action.includes('tags') ? bulkTagIds.value : undefined,
      authorIds: action.includes('authors') ? bulkAuthorIds.value : undefined,
    }
    const result = await post<BulkIllustrationResult>('/api/illustrations/bulk', body)
    toast.add({
      title: t('gallery.selection.bulkSuccess'),
      description: t('gallery.selection.bulkSummary', { affected: result.affected, requested: result.requested }),
      color: 'success',
    })
    selectedIds.value = []
    bulkTagIds.value = []
    bulkAuthorIds.value = []
    await refreshAll()
  } finally {
    bulkBusy.value = false
  }
}

async function runAutoTagBulk() {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    await post('/api/tagging/jobs', {
      illustrationIds: selectedIds.value,
      forceRetag: true,
    })
    await refreshActiveJobs()
    toast.add({
      title: t('gallery.selection.autoTagQueuedTitle'),
      description: t('gallery.selection.autoTagQueuedDesc', { count: selectedIds.value.length }),
      color: 'success',
    })
    selectedIds.value = []
  } finally {
    bulkBusy.value = false
  }
}

async function runPixivSyncBulk() {
  if (!selectedIds.value.length) return
  bulkBusy.value = true
  try {
    await post('/api/pixiv/jobs', {
      illustrationIds: selectedIds.value,
      forceResync: true,
    })
    await refreshActiveJobs()
    toast.add({
      title: t('gallery.selection.pixivSyncQueuedTitle'),
      description: t('gallery.selection.pixivSyncQueuedDesc', { count: selectedIds.value.length }),
      color: 'success',
    })
    selectedIds.value = []
  } finally {
    bulkBusy.value = false
  }
}

async function refreshAll() {
  await Promise.all([
    refreshIndex(),
    resetTimelineWindow({ year: cursorYear.value, month: cursorMonth.value }),
  ])
}

function handleTrashed(id: string) {
  selectedIds.value = selectedIds.value.filter(selectedId => selectedId !== id)
  void refreshAll()
}

function buildTimelineWindowUrl(options?: {
  cursorTarget?: { year: number; month: number }
  direction?: 'older' | 'newer'
  cursor?: TimelineKeysetCursor
}) {
  return `/api/illustrations/timeline/window${buildQuery({
    ...filterParams.value,
    cursorYear: options?.cursorTarget?.year,
    cursorMonth: options?.cursorTarget?.month,
    direction: options?.direction,
    cursorCreatedAt: options?.cursor?.createdAt,
    cursorId: options?.cursor?.id,
    limit: TIMELINE_BATCH_LIMIT,
  })}`
}

async function fetchTimelineWindow(options?: {
  cursorTarget?: { year: number; month: number }
  direction?: 'older' | 'newer'
  cursor?: TimelineKeysetCursor
}) {
  return await $fetch<IllustrationTimelineWindowDto>(buildTimelineWindowUrl(options))
}

function mergeDuplicateFiles(window: IllustrationTimelineWindowDto) {
  const next = { ...duplicateGroupsMap.value }
  for (const [checksum, ids] of Object.entries(window.duplicateFiles?.duplicateFiles ?? {})) {
    const existing = next[checksum] ?? []
    next[checksum] = Array.from(new Set([...existing, ...ids]))
  }
  duplicateGroupsMap.value = next
}

function mergeTimelineDays(incomingDays: IllustrationTimelineDayDto[]) {
  const byDay = new Map<string, IllustrationTimelineDayDto>()
  for (const day of timelineDays.value) {
    byDay.set(day.day, { day: day.day, list: [...day.list] })
  }

  for (const incoming of incomingDays) {
    const existing = byDay.get(incoming.day)
    if (!existing) {
      byDay.set(incoming.day, { day: incoming.day, list: [...incoming.list] })
      continue
    }

    const itemMap = new Map<string, IllustrationTimelineItemDto>()
    for (const item of existing.list) itemMap.set(item.id, item)
    for (const item of incoming.list) itemMap.set(item.id, item)

    const mergedList = Array.from(itemMap.values()).sort((a, b) => {
      const timeA = a.createdAt ? Date.parse(a.createdAt) : 0
      const timeB = b.createdAt ? Date.parse(b.createdAt) : 0
      if (timeA !== timeB) return timeB - timeA
      return b.id.localeCompare(a.id)
    })

    byDay.set(incoming.day, { day: incoming.day, list: mergedList })
  }

  timelineDays.value = Array.from(byDay.values()).sort((a, b) => b.day.localeCompare(a.day))
}

function applyWindowCursors(window: IllustrationTimelineWindowDto, mode: 'reset' | 'older' | 'newer') {
  if (mode === 'reset') {
    hasOlderTimeline.value = Boolean(window.hasOlder ?? window.hasMore)
    olderCursor.value = window.olderCursorCreatedAt && window.olderCursorId
      ? { createdAt: window.olderCursorCreatedAt, id: window.olderCursorId }
      : null
    hasNewerTimeline.value = Boolean(window.hasNewer)
    newerCursor.value = window.newerCursorCreatedAt && window.newerCursorId
      ? { createdAt: window.newerCursorCreatedAt, id: window.newerCursorId }
      : null
    return
  }

  if (mode === 'older') {
    hasOlderTimeline.value = Boolean(window.hasOlder ?? window.hasMore)
    olderCursor.value = window.olderCursorCreatedAt && window.olderCursorId
      ? { createdAt: window.olderCursorCreatedAt, id: window.olderCursorId }
      : null
    return
  }

  hasNewerTimeline.value = Boolean(window.hasNewer)
  newerCursor.value = window.newerCursorCreatedAt && window.newerCursorId
    ? { createdAt: window.newerCursorCreatedAt, id: window.newerCursorId }
    : null
}

async function resetTimelineWindow(cursorTarget?: { year: number; month: number }) {
  const generation = ++timelineLoadGeneration
  initialPending.value = true
  loadingOlder.value = false
  loadingNewer.value = false
  timelineError.value = null
  timelineDays.value = []
  duplicateGroupsMap.value = {}
  olderCursor.value = null
  newerCursor.value = null
  hasOlderTimeline.value = false
  hasNewerTimeline.value = false
  resetCooldownUntil = Date.now() + 650

  try {
    const window = await fetchTimelineWindow({ cursorTarget })
    if (generation !== timelineLoadGeneration) return
    mergeTimelineDays(window.result)
    mergeDuplicateFiles(window)
    applyWindowCursors(window, 'reset')

    const firstMonth = window.months[0] ?? cursorTarget
    if (firstMonth) {
      setActiveTimelineMonth(monthKey(firstMonth.year, firstMonth.month))
    }
  } catch (error) {
    if (generation !== timelineLoadGeneration) return
    timelineError.value = error instanceof Error ? error.message : 'Failed to load timeline'
  } finally {
    if (generation === timelineLoadGeneration) {
      initialPending.value = false
    }
  }
}

async function loadOlderTimeline() {
  if (initialPending.value || loadingOlder.value || !hasOlderTimeline.value || !olderCursor.value) return
  const generation = timelineLoadGeneration
  loadingOlder.value = true
  timelineError.value = null

  try {
    const window = await fetchTimelineWindow({
      direction: 'older',
      cursor: olderCursor.value,
    })
    if (generation !== timelineLoadGeneration) return
    mergeTimelineDays(window.result)
    mergeDuplicateFiles(window)
    applyWindowCursors(window, 'older')
  } catch (error) {
    if (generation !== timelineLoadGeneration) return
    timelineError.value = error instanceof Error ? error.message : 'Failed to load more'
  } finally {
    if (generation === timelineLoadGeneration) {
      loadingOlder.value = false
    }
  }
}

async function loadNewerTimeline() {
  if (initialPending.value || loadingNewer.value || isAnchoringScroll || !hasNewerTimeline.value || !newerCursor.value) return
  const generation = timelineLoadGeneration
  loadingNewer.value = true
  isAnchoringScroll = true
  timelineError.value = null

  const scrollEl = virtualGridRef.value?.getScrollContainer() ?? document.getElementById('app-scroll-container')
  const prevTotalHeight = virtualGridRef.value?.getTotalHeight() ?? 0
  const prevScrollTop = scrollEl?.scrollTop ?? 0

  try {
    const window = await fetchTimelineWindow({
      direction: 'newer',
      cursor: newerCursor.value,
    })
    if (generation !== timelineLoadGeneration) return
    mergeTimelineDays(window.result)
    mergeDuplicateFiles(window)
    applyWindowCursors(window, 'newer')

    await nextTick()
    if (scrollEl && virtualGridRef.value) {
      const nextTotalHeight = virtualGridRef.value.getTotalHeight()
      const delta = nextTotalHeight - prevTotalHeight
      if (delta > 0) {
        scrollEl.scrollTop = prevScrollTop + delta
      }
    }
  } catch (error) {
    if (generation !== timelineLoadGeneration) return
    timelineError.value = error instanceof Error ? error.message : 'Failed to load newer'
  } finally {
    if (generation === timelineLoadGeneration) {
      loadingNewer.value = false
    }
    setTimeout(() => {
      isAnchoringScroll = false
    }, 150)
  }
}

function onActiveMonthChange(key: string) {
  if (key && key !== activeTimelineMonth.value && !isAnchoringScroll) {
    setActiveTimelineMonth(key)
  }
}

function onGridNearTop(direction: 'up' | 'down') {
  if (direction !== 'up' || Date.now() < resetCooldownUntil) return
  void loadNewerTimeline()
}

function onGridNearBottom() {
  void loadOlderTimeline()
}

function setActiveTimelineMonth(key: string) {
  const parsed = parseMonthKey(key)
  if (!parsed) return
  activeTimelineMonth.value = key
  cursor.value = new Date(parsed.year, parsed.month - 1, 1)
  scheduleRouteReplace()
}

watch(allItemIds, () => {
  const currentIds = new Set(allItemIds.value)
  selectedIds.value = selectedIds.value.filter(id => currentIds.has(id))
})

onMounted(() => {
  void resetTimelineWindow(routeHasCursor.value
    ? { year: cursorYear.value, month: cursorMonth.value }
    : undefined)
})
</script>

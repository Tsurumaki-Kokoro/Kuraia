<template>
  <div class="gallery-page" :class="selectedIds.length ? 'pb-24' : ''">
    <section class="gallery-toolbar">
      <div class="gallery-scope">
        <USelect v-model="selectedSource" :items="sourceOptions" class="w-36" />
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
            :aria-label="t('gallery.densityComfortable')"
            @click="density = 'comfortable'"
          >
            <UIcon name="i-heroicons-squares-2x2" class="h-4 w-4" />
          </button>
          <button
            type="button"
            :class="density === 'dense' ? 'segmented-control-on' : ''"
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
          :loading="initialPending || loadingMore || indexPending"
          @click="refreshAll"
        />
      </div>
    </section>

    <div class="gallery-quick-filters">
      <button
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': showFavorites }"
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
        @click="toggleResolution(preset.value)"
      >
        <span>{{ preset.label }}</span>
      </button>

      <span class="quick-pill-divider" />

      <button
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': showUntagged }"
        @click="showUntagged = !showUntagged"
      >
        <UIcon name="i-heroicons-tag" class="h-3.5 w-3.5" />
        <span>{{ t('gallery.quick.untagged') }}</span>
      </button>

      <button
        type="button"
        class="quick-pill"
        :class="{ 'quick-pill-on': showMultiFile }"
        @click="showMultiFile = !showMultiFile"
      >
        <UIcon name="i-heroicons-square-2-stack" class="h-3.5 w-3.5" />
        <span>{{ t('gallery.quick.multiFile') }}</span>
      </button>
    </div>

    <div v-if="activeFilterCount" class="gallery-filter-strip">
      <button v-if="search" type="button" class="filter-chip" @click="search = ''; searchInput = ''">
        "{{ search }}" <span class="filter-chip-x">x</span>
      </button>
      <button v-if="selectedSource !== allSourcesValue" type="button" class="filter-chip" @click="selectedSource = allSourcesValue">
        {{ selectedSource }} <span class="filter-chip-x">x</span>
      </button>
      <button v-if="selectedOrientation" type="button" class="filter-chip" @click="selectedOrientation = ''">
        {{ orientationLabel(selectedOrientation) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-if="selectedResolution" type="button" class="filter-chip" @click="selectedResolution = ''">
        {{ resolutionLabel(selectedResolution) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-if="minWidth" type="button" class="filter-chip" @click="minWidth = undefined; minWidthInput = ''">
        {{ t('gallery.chips.widthMin', { px: minWidth }) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-if="minHeight" type="button" class="filter-chip" @click="minHeight = undefined; minHeightInput = ''">
        {{ t('gallery.chips.heightMin', { px: minHeight }) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-for="ext in selectedExtensions" :key="ext" type="button" class="filter-chip" @click="toggleExtension(ext)">
        .{{ ext }} <span class="filter-chip-x">x</span>
      </button>
      <button v-if="selectedCategory !== allCategoriesValue" type="button" class="filter-chip" @click="selectedCategory = allCategoriesValue">
        {{ t('gallery.chips.category', { name: selectedCategory }) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-for="tagId in selectedTags" :key="`inc-${tagId}`" type="button" class="filter-chip" @click="removeTag(tagId)">
        {{ tagLabel(tagId) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-for="tagId in excludedTags" :key="`exc-${tagId}`" type="button" class="filter-chip" @click="removeExcludedTag(tagId)">
        -{{ tagLabel(tagId) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-for="authorId in selectedAuthors" :key="authorId" type="button" class="filter-chip" @click="removeAuthor(authorId)">
        {{ authorLabel(authorId) }} <span class="filter-chip-x">x</span>
      </button>
      <button v-if="showFavorites" type="button" class="filter-chip" @click="showFavorites = false">{{ t('gallery.quick.favorites') }} <span class="filter-chip-x">x</span></button>
      <button v-if="showUntagged" type="button" class="filter-chip" @click="showUntagged = false">{{ t('gallery.quick.untagged') }} <span class="filter-chip-x">x</span></button>
      <button v-if="showUnattributed" type="button" class="filter-chip" @click="showUnattributed = false">{{ t('gallery.chips.unattributed') }} <span class="filter-chip-x">x</span></button>
      <button v-if="showMultiFile" type="button" class="filter-chip" @click="showMultiFile = false">{{ t('gallery.quick.multiFile') }} <span class="filter-chip-x">x</span></button>
      <button v-if="showMissing" type="button" class="filter-chip" @click="showMissing = false">{{ t('gallery.chips.missing') }} <span class="filter-chip-x">x</span></button>
      <button v-if="showDuplicates" type="button" class="filter-chip" @click="showDuplicates = false">{{ t('gallery.chips.duplicates') }} <span class="filter-chip-x">x</span></button>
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

        <div v-if="initialPending" class="space-y-5">
          <USkeleton v-for="n in 4" :key="n" class="h-52 rounded-lg" />
        </div>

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

        <div v-else-if="viewMode === 'timeline'" class="space-y-10">
          <section
            v-for="monthGroup in timelineMonthGroups"
            :key="monthGroup.key"
            class="gallery-month-section"
            :data-timeline-month="monthGroup.key"
          >
            <div class="gallery-month-header">
              <h2>{{ monthGroup.label }}</h2>
            </div>

            <div class="space-y-7">
              <section v-for="day in monthGroup.days" :key="day.day" class="gallery-day">
                <div class="gallery-day-header">
                  <h3>{{ formatTimelineDay(day.day) }}</h3>
                  <span class="gallery-day-count">{{ day.list.length }}</span>
                </div>

                <JustifiedTimelineGrid
                  :items="day.list"
                  :density="density"
                  :clean-mode="cleanMode"
                  :selected-ids="selectedSet"
                  :duplicate-ids="duplicateIds"
                  @open="openQuickView"
                  @toggle-select="(item, event) => toggleSelected(item.id, event)"
                  @toggle-favorite="toggleFavorite"
                  @filter-tag="addTagFilter"
                />
              </section>
            </div>
          </section>
        </div>

        <section v-else class="gallery-day">
          <JustifiedTimelineGrid
            :items="allItems"
            :density="density"
            :clean-mode="cleanMode"
            :selected-ids="selectedSet"
            :duplicate-ids="duplicateIds"
            @open="openQuickView"
            @toggle-select="(item, event) => toggleSelected(item.id, event)"
            @toggle-favorite="toggleFavorite"
            @filter-tag="addTagFilter"
          />
        </section>

        <div ref="loadMoreTrigger" class="gallery-load-sentinel">
          <div v-if="loadingMore" class="flex items-center justify-center gap-2 text-sm" style="color: var(--app-muted);">
            <UIcon name="i-heroicons-arrow-path" class="h-4 w-4 animate-spin" />
            {{ t('gallery.loadingEarlier') }}
          </div>
          <UButton
            v-else-if="hasMoreTimeline"
            :label="t('gallery.loadEarlier')"
            color="neutral"
            variant="outline"
            icon="i-heroicons-arrow-down"
            @click="loadMoreTimeline"
          />
          <p v-else-if="timelineDays.length" class="text-center text-xs font-semibold uppercase tracking-[0.18em]" style="color: var(--app-muted);">
            {{ t('gallery.endOfLibrary') }}
          </p>
          <p v-if="timelineError" class="mt-2 text-center text-sm text-red-600">
            {{ timelineError }}
          </p>
        </div>
      </main>

      <aside ref="railRef" class="gallery-rail">
        <div
          v-if="hoveredRailTooltip"
          class="gallery-rail-tooltip"
          :style="{ top: `${hoveredRailTooltip.top}px` }"
        >
          {{ hoveredRailTooltip.label }}
        </div>
        <div class="gallery-rail-track">
          <div v-for="year in timelineIndex?.years ?? []" :key="year.year" class="gallery-rail-year">
            <button
              type="button"
              :class="activeTimelineYear === year.year ? 'gallery-rail-year-on' : ''"
              @click="jumpToMonth(year.year, year.months[0]?.month ?? 1)"
            >
              {{ year.year }}
            </button>
            <div class="gallery-rail-months">
              <button
                v-for="month in year.months"
                :key="`${year.year}-${month.month}`"
                type="button"
                class="gallery-rail-month-btn"
                :aria-label="`${year.year}-${String(month.month).padStart(2, '0')} (${month.count})`"
                :class="[
                  activeTimelineMonth === monthKey(year.year, month.month) ? 'gallery-rail-month-on' : '',
                  loadedMonthKeys.has(monthKey(year.year, month.month)) ? 'gallery-rail-month-loaded' : '',
                ]"
                @click="jumpToMonth(year.year, month.month)"
                @mouseenter="showRailTooltip($event, `${year.year}-${String(month.month).padStart(2, '0')} · ${month.count}`)"
                @mouseleave="hideRailTooltip"
                @focus="showRailTooltip($event, `${year.year}-${String(month.month).padStart(2, '0')} · ${month.count}`)"
                @blur="hideRailTooltip"
              >
                <span class="gallery-rail-month-num">{{ String(month.month).padStart(2, '0') }}</span>
                <span class="gallery-rail-month-dot" />
              </button>
            </div>
          </div>
        </div>
      </aside>
    </div>

    <section v-if="selectedIds.length" class="selection-bar">
      <div class="flex items-center gap-2">
        <UBadge color="primary" variant="solid" :label="t('gallery.selection.selected', { count: selectedIds.length })" />
        <UButton icon="i-heroicons-x-mark" :label="t('common.deselectAll')" color="neutral" variant="ghost" size="sm" @click="clearSelection" />
      </div>
      <div class="selection-actions">
        <USelectMenu
          v-model="bulkTagIds"
          :items="tagOptions"
          value-key="value"
          multiple
          :search-input="{ placeholder: t('gallery.selection.searchTags') }"
          :placeholder="t('gallery.selection.tagsPlaceholder')"
          class="w-40"
        />
        <UButton icon="i-heroicons-tag" :label="t('gallery.selection.addTags')" color="neutral" variant="outline" size="sm" :disabled="!bulkTagIds.length || bulkBusy" @click="runBulk('add-tags')" />
        <USelectMenu
          v-model="bulkAuthorIds"
          :items="authorOptions"
          value-key="value"
          multiple
          :search-input="{ placeholder: t('gallery.selection.searchAuthors') }"
          :placeholder="t('gallery.selection.authorsPlaceholder')"
          class="w-44"
        />
        <UButton icon="i-heroicons-user-plus" :label="t('gallery.selection.addAuthors')" color="neutral" variant="outline" size="sm" :disabled="!bulkAuthorIds.length || bulkBusy" @click="runBulk('add-authors')" />
        <UButton icon="i-heroicons-star-solid" :label="t('gallery.selection.favorite')" color="neutral" variant="outline" size="sm" :loading="bulkBusy" @click="runBulk('favorite')" />
        <UButton icon="i-heroicons-star" :label="t('gallery.selection.unfavorite')" color="neutral" variant="outline" size="sm" :loading="bulkBusy" @click="runBulk('unfavorite')" />
        <UButton icon="i-heroicons-trash" :label="t('gallery.selection.trash')" color="error" variant="outline" size="sm" :loading="bulkBusy" @click="runBulk('trash')" />
      </div>
    </section>

    <USlideover v-model:open="filtersOpen" :title="t('gallery.filterDrawer.title')" :description="t('gallery.filterDrawer.description')" :ui="{ content: 'max-w-md' }">
      <template #body>
        <div class="space-y-5">
          <!-- 1. Visual Specs -->
          <section class="filter-section">
            <h3 class="filter-section-title">{{ t('gallery.filterDrawer.visualSpecs') }}</h3>

            <UFormField :label="t('gallery.filterDrawer.orientation')">
              <div class="flex flex-wrap gap-1.5">
                <button
                  type="button"
                  class="quick-pill"
                  :class="{ 'quick-pill-on': !selectedOrientation }"
                  @click="selectedOrientation = ''"
                >
                  {{ t('common.all') }}
                </button>
                <button
                  v-for="opt in orientationOptions"
                  :key="opt.value"
                  type="button"
                  class="quick-pill"
                  :class="{ 'quick-pill-on': selectedOrientation === opt.value }"
                  @click="toggleOrientation(opt.value)"
                >
                  <UIcon :name="opt.icon" class="h-3.5 w-3.5" />
                  <span>{{ opt.label }}</span>
                </button>
              </div>
            </UFormField>

            <UFormField :label="t('gallery.filterDrawer.resolution')">
              <div class="flex flex-wrap gap-1.5">
                <button
                  type="button"
                  class="quick-pill"
                  :class="{ 'quick-pill-on': !selectedResolution }"
                  @click="selectedResolution = ''"
                >
                  {{ t('common.any') }}
                </button>
                <button
                  v-for="preset in resolutionPresets"
                  :key="preset.value"
                  type="button"
                  class="quick-pill"
                  :class="{ 'quick-pill-on': selectedResolution === preset.value }"
                  @click="toggleResolution(preset.value)"
                >
                  <span>{{ preset.label }}</span>
                </button>
              </div>
            </UFormField>

            <div class="grid grid-cols-2 gap-2.5">
              <UFormField :label="t('gallery.filterDrawer.minWidth')">
                <UInput v-model="minWidthInput" type="number" min="0" :placeholder="t('gallery.filterDrawer.minWidthPlaceholder')" />
              </UFormField>
              <UFormField :label="t('gallery.filterDrawer.minHeight')">
                <UInput v-model="minHeightInput" type="number" min="0" :placeholder="t('gallery.filterDrawer.minHeightPlaceholder')" />
              </UFormField>
            </div>

            <UFormField :label="t('gallery.filterDrawer.fileFormat')">
              <div class="flex flex-wrap gap-1.5">
                <button
                  v-for="ext in extensionOptions"
                  :key="ext"
                  type="button"
                  class="quick-pill uppercase"
                  :class="{ 'quick-pill-on': selectedExtensions.includes(ext) }"
                  @click="toggleExtension(ext)"
                >
                  {{ ext }}
                </button>
              </div>
            </UFormField>
          </section>

          <!-- 2. Tags & Authors -->
          <section class="filter-section">
            <h3 class="filter-section-title">{{ t('gallery.filterDrawer.tagsAuthors') }}</h3>

            <UFormField :label="t('gallery.filterDrawer.includeTags')">
              <div class="space-y-2">
                <USelectMenu
                  v-model="selectedTags"
                  v-model:search-term="tagSearch"
                  :items="tagOptions"
                  value-key="value"
                  multiple
                  :search-input="{ placeholder: t('gallery.selection.searchTags') }"
                  :placeholder="t('gallery.filterDrawer.filterTags')"
                />
                <div class="segmented-control w-full">
                  <button
                    type="button"
                    class="flex-1"
                    :class="tagMatchMode === 'all' ? 'segmented-control-on' : ''"
                    @click="tagMatchMode = 'all'"
                  >
                    {{ t('gallery.filterDrawer.matchAll') }}
                  </button>
                  <button
                    type="button"
                    class="flex-1"
                    :class="tagMatchMode === 'any' ? 'segmented-control-on' : ''"
                    @click="tagMatchMode = 'any'"
                  >
                    {{ t('gallery.filterDrawer.matchAny') }}
                  </button>
                </div>
              </div>
            </UFormField>

            <UFormField :label="t('gallery.filterDrawer.excludeTags')">
              <USelectMenu
                v-model="excludedTags"
                v-model:search-term="tagSearch"
                :items="tagOptions"
                value-key="value"
                multiple
                :search-input="{ placeholder: t('gallery.filterDrawer.searchExcludeTags') }"
                :placeholder="t('gallery.filterDrawer.excludeTags')"
              />
            </UFormField>

            <UFormField :label="t('gallery.filterDrawer.tagCategory')">
              <USelect v-model="selectedCategory" :items="categoryOptions" class="w-full" />
            </UFormField>

            <UFormField :label="t('gallery.filterDrawer.authors')">
              <USelectMenu
                v-model="selectedAuthors"
                v-model:search-term="authorSearch"
                :items="authorOptions"
                value-key="value"
                multiple
                :search-input="{ placeholder: t('gallery.selection.searchAuthors') }"
                :placeholder="t('gallery.filterDrawer.filterAuthors')"
              />
            </UFormField>
          </section>

          <!-- 3. Library Health -->
          <section class="filter-section">
            <h3 class="filter-section-title">{{ t('gallery.filterDrawer.libraryHealth') }}</h3>
            <div class="space-y-2">
              <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showFavorites }" @click="showFavorites = !showFavorites">
                <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-star" class="h-4 w-4" /> {{ t('gallery.quick.favorites') }}</span>
                <UIcon v-if="showFavorites" name="i-heroicons-check" class="h-4 w-4" />
              </button>
              <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showUntagged }" @click="showUntagged = !showUntagged">
                <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-tag" class="h-4 w-4" /> {{ t('gallery.quick.untagged') }}</span>
                <UIcon v-if="showUntagged" name="i-heroicons-check" class="h-4 w-4" />
              </button>
              <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showUnattributed }" @click="showUnattributed = !showUnattributed">
                <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-user" class="h-4 w-4" /> {{ t('gallery.chips.unattributed') }}</span>
                <UIcon v-if="showUnattributed" name="i-heroicons-check" class="h-4 w-4" />
              </button>
              <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showMultiFile }" @click="showMultiFile = !showMultiFile">
                <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-square-2-stack" class="h-4 w-4" /> {{ t('gallery.filterDrawer.multiFileSets') }}</span>
                <UIcon v-if="showMultiFile" name="i-heroicons-check" class="h-4 w-4" />
              </button>
              <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showMissing }" @click="showMissing = !showMissing">
                <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-exclamation-triangle" class="h-4 w-4" /> {{ t('gallery.filterDrawer.missingFiles') }}</span>
                <UIcon v-if="showMissing" name="i-heroicons-check" class="h-4 w-4" />
              </button>
              <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showDuplicates }" @click="showDuplicates = !showDuplicates">
                <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-document-duplicate" class="h-4 w-4" /> {{ t('gallery.chips.duplicates') }}</span>
                <UIcon v-if="showDuplicates" name="i-heroicons-check" class="h-4 w-4" />
              </button>
            </div>
          </section>
        </div>
      </template>
      <template #footer>
        <div class="flex w-full justify-between gap-2">
          <UButton :label="t('common.clearAll')" color="neutral" variant="outline" @click="clearFilters" />
          <UButton :label="t('common.close')" color="primary" @click="() => { filtersOpen = false }" />
        </div>
      </template>
    </USlideover>

    <USlideover
      v-model:open="timeNavOpen"
      side="bottom"
      :title="t('gallery.timeNav.title')"
      :description="t('gallery.timeNav.description')"
    >
      <template #body>
        <div class="grid max-h-[60vh] gap-4 overflow-y-auto pb-3 sm:grid-cols-2">
          <section v-for="year in timelineIndex?.years ?? []" :key="year.year" class="rounded-lg border p-3" style="border-color: var(--app-border);">
            <div class="mb-3 flex items-center justify-between">
              <strong class="text-sm">{{ year.year }}</strong>
              <span class="text-xs" style="color: var(--app-muted);">{{ t('gallery.timeNav.itemsCount', { count: year.count }) }}</span>
            </div>
            <div class="grid grid-cols-3 gap-2">
              <button
                v-for="month in year.months"
                :key="`${year.year}-${month.month}`"
                type="button"
                class="tool-button justify-center"
                :class="{ 'tool-button-on': activeTimelineMonth === monthKey(year.year, month.month) }"
                @click="jumpToMonth(year.year, month.month); timeNavOpen = false"
              >
                {{ monthShort(month.month) }}
              </button>
            </div>
          </section>
        </div>
      </template>
    </USlideover>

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
import { useIntersectionObserver, watchDebounced } from '@vueuse/core'
import type {
  AuthorListItemDto,
  BulkIllustrationRequest,
  BulkIllustrationResult,
  BulkIllustrationAction,
  IllustrationQueryParams,
  IllustrationTimelineDayDto,
  IllustrationTimelineIndexDto,
  IllustrationTimelineItemDto,
  IllustrationTimelineMemoryDto,
  IllustrationTimelineWindowDto,
  IllustrationTimelineWindowMonthDto,
  PagedResult,
  StorageRootStatDto,
  TagListItemDto,
} from '~/types/api'
import { formatDateShort, getIntlLocale } from '~/utils/format'
import { buildQuery, normalizeQuery, readQueryArray, readQueryBoolean, readQueryNumber, readQueryString } from '~/utils/query'

type ViewMode = 'timeline' | 'mosaic'
type Density = 'comfortable' | 'dense'
type Orientation = '' | 'landscape' | 'portrait' | 'square'
type ResolutionPreset = '' | 'low' | 'hd' | '2k' | '4k'
interface TimelineMonthGroup {
  key: string
  year: number
  month: number
  label: string
  days: IllustrationTimelineDayDto[]
}

const route = useRoute()
const router = useRouter()
const toast = useToast()
const { t, locale } = useI18n()
const { put, post } = useApi()

const now = new Date()
const allSourcesValue = '__all__'
const allCategoriesValue = '__all__'
const validViewModes = new Set<ViewMode>(['timeline', 'mosaic'])
const validDensity = new Set<Density>(['comfortable', 'dense'])
const validOrientations = new Set<Orientation>(['landscape', 'portrait', 'square'])
const validResolutions = new Set<ResolutionPreset>(['low', 'hd', '2k', '4k'])

const orientationOptions = computed(() => [
  { value: 'landscape' as const, label: t('gallery.quick.landscape'), icon: 'i-heroicons-rectangle-group' },
  { value: 'portrait' as const, label: t('gallery.quick.portrait'), icon: 'i-heroicons-device-phone-mobile' },
  { value: 'square' as const, label: t('gallery.quick.square'), icon: 'i-heroicons-stop' },
])

const resolutionPresets = computed(() => [
  { value: 'hd' as const, label: t('gallery.quick.hd'), minLongEdge: 1920, maxLongEdge: undefined },
  { value: '2k' as const, label: t('gallery.quick.res2k'), minLongEdge: 2560, maxLongEdge: undefined },
  { value: '4k' as const, label: t('gallery.quick.res4k'), minLongEdge: 3840, maxLongEdge: undefined },
  { value: 'low' as const, label: t('gallery.quick.low'), minLongEdge: undefined, maxLongEdge: 1199 },
])

const extensionOptions = ['png', 'jpg', 'jpeg', 'webp', 'gif']

const cursor = ref(new Date(now.getFullYear(), now.getMonth(), 1))
const viewMode = ref<ViewMode>('timeline')
const density = ref<Density>('comfortable')
const cleanMode = ref(false)
const searchInput = ref('')
const search = ref('')
const selectedSource = ref(allSourcesValue)
const selectedCategory = ref(allCategoriesValue)
const selectedTags = ref<string[]>([])
const excludedTags = ref<string[]>([])
const tagMatchMode = ref<'all' | 'any'>('all')
const selectedAuthors = ref<string[]>([])
const selectedOrientation = ref<Orientation>('')
const selectedResolution = ref<ResolutionPreset>('')
const minWidthInput = ref('')
const minHeightInput = ref('')
const minWidth = ref<number | undefined>(undefined)
const minHeight = ref<number | undefined>(undefined)
const selectedExtensions = ref<string[]>([])
const showFavorites = ref(false)
const showUntagged = ref(false)
const showUnattributed = ref(false)
const showMultiFile = ref(false)
const showMissing = ref(false)
const showDuplicates = ref(false)
const tagSearch = ref('')
const authorSearch = ref('')
const filtersOpen = ref(false)
const timeNavOpen = ref(false)
const selectedIds = ref<string[]>([])
const bulkTagIds = ref<string[]>([])
const bulkAuthorIds = ref<string[]>([])
const bulkBusy = ref(false)
const quickViewOpen = ref(false)
const quickViewIndex = ref(0)
const timelineWindows = ref<IllustrationTimelineWindowDto[]>([])
const initialPending = ref(false)
const loadingMore = ref(false)
const timelineError = ref<string | null>(null)
const hasMoreTimeline = ref(false)
const nextCursor = ref<{ year: number; month: number } | null>(null)
const activeTimelineMonth = ref('')
const loadMoreTrigger = ref<HTMLElement | null>(null)
let isApplyingRouteQuery = false
let isReplacingRoute = false
let timelineLoadGeneration = 0
let routeReplaceTimer: ReturnType<typeof setTimeout> | undefined
let monthObserver: IntersectionObserver | undefined

const cursorYear = computed(() => cursor.value.getFullYear())
const cursorMonth = computed(() => cursor.value.getMonth() + 1)
const routeHasCursor = computed(() => route.query.fromYear !== undefined || route.query.fromMonth !== undefined)

const { data: roots } = useLazyFetch<StorageRootStatDto[]>('/api/storage-roots')
const { data: categoriesData } = useLazyFetch<string[]>('/api/tags/categories')
const { data: tagData } = useLazyFetch<PagedResult<TagListItemDto>>('/api/tags', {
  query: computed(() => ({ page: 1, pageSize: 100, search: tagSearch.value || undefined, sortBy: 'name', sortDirection: 'asc' })),
})
const { data: authorData } = useLazyFetch<PagedResult<AuthorListItemDto>>('/api/authors', {
  query: computed(() => ({ page: 1, pageSize: 100, search: authorSearch.value || undefined, sortBy: 'name', sortDirection: 'asc' })),
})

const sourceOptions = computed(() => [
  { label: t('gallery.allLibraries'), value: allSourcesValue },
  ...((roots.value ?? []).map(root => ({
    label: root.name,
    value: root.name,
  }))),
])

const categoryOptions = computed(() => [
  { label: t('gallery.allCategories'), value: allCategoriesValue },
  ...((categoriesData.value ?? []).map(category => ({
    label: category,
    value: category,
  }))),
])

const tagOptions = computed(() => (tagData.value?.items ?? []).map(tag => ({
  label: tag.category ? `${tag.name} · ${tag.category}` : tag.name,
  value: tag.id,
})))

const authorOptions = computed(() => (authorData.value?.items ?? []).map(author => ({
  label: author.name,
  value: author.id,
})))

const activeResolutionPreset = computed(() =>
  resolutionPresets.value.find(preset => preset.value === selectedResolution.value),
)

const activeFilterCount = computed(() =>
  [
    Boolean(search.value),
    selectedSource.value !== allSourcesValue,
    selectedCategory.value !== allCategoriesValue,
    selectedTags.value.length > 0,
    excludedTags.value.length > 0,
    selectedAuthors.value.length > 0,
    Boolean(selectedOrientation.value),
    Boolean(selectedResolution.value),
    Boolean(minWidth.value),
    Boolean(minHeight.value),
    selectedExtensions.value.length > 0,
    showFavorites.value,
    showUntagged.value,
    showUnattributed.value,
    showMultiFile.value,
    showMissing.value,
    showDuplicates.value,
  ].filter(Boolean).length,
)

const filterParams = computed<IllustrationQueryParams>(() => ({
  search: search.value || undefined,
  source: selectedSource.value !== allSourcesValue ? selectedSource.value : undefined,
  category: selectedCategory.value !== allCategoriesValue ? selectedCategory.value : undefined,
  isFavorite: showFavorites.value || undefined,
  tagIds: selectedTags.value.length ? selectedTags.value : undefined,
  tagMatchMode: selectedTags.value.length > 1 ? tagMatchMode.value : undefined,
  excludeTagIds: excludedTags.value.length ? excludedTags.value : undefined,
  authorIds: selectedAuthors.value.length ? selectedAuthors.value : undefined,
  orientation: selectedOrientation.value || undefined,
  minLongEdge: activeResolutionPreset.value?.minLongEdge,
  maxLongEdge: activeResolutionPreset.value?.maxLongEdge,
  minWidth: minWidth.value || undefined,
  minHeight: minHeight.value || undefined,
  extensions: selectedExtensions.value.length ? selectedExtensions.value : undefined,
  untagged: showUntagged.value || undefined,
  unattributed: showUnattributed.value || undefined,
  hasMultipleFiles: showMultiFile.value || undefined,
  hasMissingFiles: showMissing.value || undefined,
  hasDuplicates: showDuplicates.value || undefined,
}))

const timelineIndexUrl = computed(() => `/api/illustrations/timeline/index${buildQuery(filterParams.value)}`)

const { data: timelineIndex, pending: indexPending, refresh: refreshIndex } = useLazyFetch<IllustrationTimelineIndexDto>(timelineIndexUrl, {
  watch: [timelineIndexUrl],
})

const timelineDays = computed(() => timelineWindows.value.flatMap(window => window.result))
const allItems = computed(() => timelineDays.value.flatMap(day => day.list))
const allItemIds = computed(() => allItems.value.map(item => item.id))
const selectedSet = computed(() => new Set(selectedIds.value))
const memoryCards = computed(() => timelineIndex.value?.memories.filter(memory => memory.coverFileIds.length) ?? [])
const duplicateIds = computed(() => {
  const groups = timelineWindows.value.flatMap(window => Object.values(window.duplicateFiles.duplicateFiles))
  return new Set(groups.filter(ids => ids.length > 1).flat())
})
const loadedMonths = computed(() => {
  const seen = new Set<string>()
  const months: IllustrationTimelineWindowMonthDto[] = []
  for (const window of timelineWindows.value) {
    for (const month of window.months) {
      const key = monthKey(month.year, month.month)
      if (seen.has(key)) continue
      seen.add(key)
      months.push(month)
    }
  }
  return months
})
const loadedMonthKeys = computed(() => new Set(loadedMonths.value.map(month => monthKey(month.year, month.month))))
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

function tagLabel(id: string) {
  return tagOptions.value.find(tag => tag.value === id)?.label || id
}

function authorLabel(id: string) {
  return authorOptions.value.find(author => author.value === id)?.label || id
}

function orientationLabel(value: Orientation) {
  return orientationOptions.value.find(opt => opt.value === value)?.label || value
}

function resolutionLabel(value: ResolutionPreset) {
  return resolutionPresets.value.find(preset => preset.value === value)?.label || value
}

function toggleOrientation(value: Exclude<Orientation, ''>) {
  selectedOrientation.value = selectedOrientation.value === value ? '' : value
}

function toggleResolution(value: Exclude<ResolutionPreset, ''>) {
  selectedResolution.value = selectedResolution.value === value ? '' : value
}

function toggleExtension(ext: string) {
  selectedExtensions.value = selectedExtensions.value.includes(ext)
    ? selectedExtensions.value.filter(item => item !== ext)
    : [...selectedExtensions.value, ext]
}

function addTagFilter(tagId: string) {
  if (!selectedTags.value.includes(tagId)) {
    selectedTags.value = [...selectedTags.value, tagId]
  }
}

function removeTag(id: string) {
  selectedTags.value = selectedTags.value.filter(tagId => tagId !== id)
}

function removeExcludedTag(id: string) {
  excludedTags.value = excludedTags.value.filter(tagId => tagId !== id)
}

function removeAuthor(id: string) {
  selectedAuthors.value = selectedAuthors.value.filter(authorId => authorId !== id)
}

function clearFilters() {
  searchInput.value = ''
  search.value = ''
  selectedSource.value = allSourcesValue
  selectedCategory.value = allCategoriesValue
  selectedTags.value = []
  excludedTags.value = []
  tagMatchMode.value = 'all'
  selectedAuthors.value = []
  selectedOrientation.value = ''
  selectedResolution.value = ''
  minWidthInput.value = ''
  minHeightInput.value = ''
  minWidth.value = undefined
  minHeight.value = undefined
  selectedExtensions.value = []
  showFavorites.value = false
  showUntagged.value = false
  showUnattributed.value = false
  showMultiFile.value = false
  showMissing.value = false
  showDuplicates.value = false
}

async function jumpToMonth(year: number, month: number) {
  if (!month) return
  const key = monthKey(year, month)
  setActiveTimelineMonth(key)

  if (loadedMonthKeys.value.has(key)) {
    await nextTick()
    scrollToMonth(key)
    return
  }

  await resetTimelineWindow({ year, month })
  await nextTick()
  scrollToMonth(key)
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

function monthShort(month: number) {
  return new Intl.DateTimeFormat(getIntlLocale(locale.value), { month: 'short' }).format(new Date(2020, month - 1, 1))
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

const lastSelectedId = ref<string | null>(null)
const railRef = ref<HTMLElement | null>(null)
const hoveredRailTooltip = ref<{ label: string; top: number } | null>(null)

function showRailTooltip(event: Event, label: string) {
  const target = event.currentTarget as HTMLElement | null
  const rail = railRef.value
  if (!target || !rail) return
  const targetRect = target.getBoundingClientRect()
  const railRect = rail.getBoundingClientRect()
  hoveredRailTooltip.value = {
    label,
    top: targetRect.top - railRect.top + targetRect.height / 2,
  }
}

function hideRailTooltip() {
  hoveredRailTooltip.value = null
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

async function refreshAll() {
  await Promise.all([
    refreshIndex(),
    resetTimelineWindow({ year: cursorYear.value, month: cursorMonth.value }),
  ])
}

function handleTrashed(id: string) {
  selectedIds.value = selectedIds.value.filter(selectedId => selectedId !== id)
  refreshAll()
}

function buildTimelineWindowUrl(cursorTarget?: { year: number; month: number }) {
  return `/api/illustrations/timeline/window${buildQuery({
    ...filterParams.value,
    cursorYear: cursorTarget?.year,
    cursorMonth: cursorTarget?.month,
    takeMonths: 3,
  })}`
}

async function fetchTimelineWindow(cursorTarget?: { year: number; month: number }) {
  return await $fetch<IllustrationTimelineWindowDto>(buildTimelineWindowUrl(cursorTarget))
}

function mergeTimelineWindow(window: IllustrationTimelineWindowDto) {
  const existingKeys = new Set(loadedMonths.value.map(month => monthKey(month.year, month.month)))
  const acceptedKeys = new Set(
    window.months
      .map(month => monthKey(month.year, month.month))
      .filter(key => !existingKeys.has(key)),
  )
  const nextWindow = {
    ...window,
    months: window.months.filter(month => acceptedKeys.has(monthKey(month.year, month.month))),
    result: window.result.filter(day => acceptedKeys.has(monthKey(parseDayParts(day.day).year, parseDayParts(day.day).month))),
  }

  if (nextWindow.months.length || nextWindow.result.length) {
    timelineWindows.value = [...timelineWindows.value, nextWindow]
  }

  hasMoreTimeline.value = window.hasMore
  nextCursor.value = window.nextCursorYear && window.nextCursorMonth
    ? { year: window.nextCursorYear, month: window.nextCursorMonth }
    : null
}

async function resetTimelineWindow(cursorTarget?: { year: number; month: number }) {
  const generation = ++timelineLoadGeneration
  initialPending.value = true
  loadingMore.value = false
  timelineError.value = null
  timelineWindows.value = []
  nextCursor.value = null
  hasMoreTimeline.value = false

  try {
    const window = await fetchTimelineWindow(cursorTarget)
    if (generation !== timelineLoadGeneration) return
    timelineWindows.value = [window]
    hasMoreTimeline.value = window.hasMore
    nextCursor.value = window.nextCursorYear && window.nextCursorMonth
      ? { year: window.nextCursorYear, month: window.nextCursorMonth }
      : null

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

async function loadMoreTimeline() {
  if (initialPending.value || loadingMore.value || !hasMoreTimeline.value || !nextCursor.value) return
  loadingMore.value = true
  timelineError.value = null

  try {
    const window = await fetchTimelineWindow(nextCursor.value)
    mergeTimelineWindow(window)
  } catch (error) {
    timelineError.value = error instanceof Error ? error.message : 'Failed to load more'
  } finally {
    loadingMore.value = false
  }
}

function scrollToMonth(key: string) {
  document.querySelector(`[data-timeline-month="${key}"]`)?.scrollIntoView({
    behavior: 'smooth',
    block: 'start',
  })
}

function setActiveTimelineMonth(key: string) {
  const parsed = parseMonthKey(key)
  if (!parsed) return
  activeTimelineMonth.value = key
  cursor.value = new Date(parsed.year, parsed.month - 1, 1)
  scheduleRouteReplace()
}

function scheduleRouteReplace() {
  if (isApplyingRouteQuery) return
  if (routeReplaceTimer) clearTimeout(routeReplaceTimer)
  routeReplaceTimer = setTimeout(() => {
    void replaceRouteQuery()
  }, 160)
}

async function replaceRouteQuery() {
  const nextQuery = buildRouteQuery()
  if (normalizeQuery(route.query) === normalizeQuery(nextQuery)) return
  isReplacingRoute = true
  try {
    await router.replace({ query: nextQuery })
    await nextTick()
  } finally {
    isReplacingRoute = false
  }
}

function observeTimelineMonths() {
  monthObserver?.disconnect()
  if (!import.meta.client) return

  const visibility = new Map<string, number>()
  monthObserver = new IntersectionObserver((entries) => {
    for (const entry of entries) {
      const key = (entry.target as HTMLElement).dataset.timelineMonth
      if (!key) continue

      if (entry.isIntersecting) {
        visibility.set(key, Math.abs(entry.boundingClientRect.top - 128))
      } else {
        visibility.delete(key)
      }
    }

    const nextKey = Array.from(visibility.entries()).sort((left, right) => left[1] - right[1])[0]?.[0]
    if (nextKey && nextKey !== activeTimelineMonth.value) {
      setActiveTimelineMonth(nextKey)
    }
  }, {
    rootMargin: '-18% 0px -62% 0px',
    threshold: [0, 0.1, 0.35],
  })

  document.querySelectorAll<HTMLElement>('[data-timeline-month]').forEach((element) => {
    monthObserver?.observe(element)
  })
}

function applyRouteQuery() {
  isApplyingRouteQuery = true
  const previousMonthKey = monthKey(cursorYear.value, cursorMonth.value)

  cursor.value = new Date(
    readQueryNumber(route.query.fromYear, now.getFullYear()),
    readQueryNumber(route.query.fromMonth, now.getMonth() + 1, 1) - 1,
    1,
  )
  search.value = readQueryString(route.query.search)
  searchInput.value = search.value
  selectedSource.value = readQueryString(route.query.source, allSourcesValue)
  selectedCategory.value = readQueryString(route.query.category, allCategoriesValue)
  selectedTags.value = readQueryArray(route.query.tagIds)
  excludedTags.value = readQueryArray(route.query.excludeTagIds)
  const nextTagMatchMode = readQueryString(route.query.tagMatchMode, 'all')
  tagMatchMode.value = nextTagMatchMode === 'any' ? 'any' : 'all'
  selectedAuthors.value = readQueryArray(route.query.authorIds)

  const nextOrientation = readQueryString(route.query.orientation, '') as Orientation
  selectedOrientation.value = validOrientations.has(nextOrientation) ? nextOrientation : ''

  const minLongEdgeQuery = readQueryNumber(route.query.minLongEdge, 0, 1)
  const maxLongEdgeQuery = readQueryNumber(route.query.maxLongEdge, 0, 1)
  if (minLongEdgeQuery >= 3840) selectedResolution.value = '4k'
  else if (minLongEdgeQuery >= 2560) selectedResolution.value = '2k'
  else if (minLongEdgeQuery >= 1920) selectedResolution.value = 'hd'
  else if (maxLongEdgeQuery > 0 && maxLongEdgeQuery <= 1200) selectedResolution.value = 'low'
  else selectedResolution.value = ''

  const parsedMinWidth = readQueryNumber(route.query.minWidth, 0, 1)
  minWidth.value = parsedMinWidth > 0 ? parsedMinWidth : undefined
  minWidthInput.value = minWidth.value ? String(minWidth.value) : ''

  const parsedMinHeight = readQueryNumber(route.query.minHeight, 0, 1)
  minHeight.value = parsedMinHeight > 0 ? parsedMinHeight : undefined
  minHeightInput.value = minHeight.value ? String(minHeight.value) : ''

  selectedExtensions.value = readQueryArray(route.query.extensions)
  showFavorites.value = readQueryBoolean(route.query.isFavorite)
  showUntagged.value = readQueryBoolean(route.query.untagged)
  showUnattributed.value = readQueryBoolean(route.query.unattributed)
  showMultiFile.value = readQueryBoolean(route.query.hasMultipleFiles)
  showMissing.value = readQueryBoolean(route.query.hasMissingFiles)
  showDuplicates.value = readQueryBoolean(route.query.hasDuplicates)

  const nextView = readQueryString(route.query.view, 'timeline') as ViewMode
  viewMode.value = validViewModes.has(nextView) ? nextView : 'timeline'

  const nextDensity = readQueryString(route.query.density, 'comfortable') as Density
  density.value = validDensity.has(nextDensity) ? nextDensity : 'comfortable'
  cleanMode.value = readQueryBoolean(route.query.clean)

  const nextMonthKey = monthKey(cursorYear.value, cursorMonth.value)
  if (!isReplacingRoute && timelineWindows.value.length && previousMonthKey !== nextMonthKey) {
    void resetTimelineWindow({ year: cursorYear.value, month: cursorMonth.value })
  }

  void nextTick(() => {
    isApplyingRouteQuery = false
  })
}

function buildRouteQuery() {
  return {
    fromYear: String(cursorYear.value),
    fromMonth: String(cursorMonth.value),
    ...(search.value ? { search: search.value } : {}),
    ...(selectedSource.value !== allSourcesValue ? { source: selectedSource.value } : {}),
    ...(selectedCategory.value !== allCategoriesValue ? { category: selectedCategory.value } : {}),
    ...(selectedTags.value.length ? { tagIds: selectedTags.value } : {}),
    ...(selectedTags.value.length > 1 && tagMatchMode.value !== 'all' ? { tagMatchMode: tagMatchMode.value } : {}),
    ...(excludedTags.value.length ? { excludeTagIds: excludedTags.value } : {}),
    ...(selectedAuthors.value.length ? { authorIds: selectedAuthors.value } : {}),
    ...(selectedOrientation.value ? { orientation: selectedOrientation.value } : {}),
    ...(activeResolutionPreset.value?.minLongEdge ? { minLongEdge: String(activeResolutionPreset.value.minLongEdge) } : {}),
    ...(activeResolutionPreset.value?.maxLongEdge ? { maxLongEdge: String(activeResolutionPreset.value.maxLongEdge) } : {}),
    ...(minWidth.value ? { minWidth: String(minWidth.value) } : {}),
    ...(minHeight.value ? { minHeight: String(minHeight.value) } : {}),
    ...(selectedExtensions.value.length ? { extensions: selectedExtensions.value } : {}),
    ...(showFavorites.value ? { isFavorite: 'true' } : {}),
    ...(showUntagged.value ? { untagged: 'true' } : {}),
    ...(showUnattributed.value ? { unattributed: 'true' } : {}),
    ...(showMultiFile.value ? { hasMultipleFiles: 'true' } : {}),
    ...(showMissing.value ? { hasMissingFiles: 'true' } : {}),
    ...(showDuplicates.value ? { hasDuplicates: 'true' } : {}),
    ...(viewMode.value !== 'timeline' ? { view: viewMode.value } : {}),
    ...(density.value !== 'comfortable' ? { density: density.value } : {}),
    ...(cleanMode.value ? { clean: 'true' } : {}),
  }
}

watch(() => route.query, applyRouteQuery, { immediate: true })

watchDebounced(searchInput, (value) => {
  if (isApplyingRouteQuery) return
  search.value = value.trim()
}, { debounce: 300 })

watchDebounced([minWidthInput, minHeightInput], ([w, h]) => {
  if (isApplyingRouteQuery) return
  const parsedW = Number(w)
  const parsedH = Number(h)
  minWidth.value = Number.isFinite(parsedW) && parsedW > 0 ? Math.floor(parsedW) : undefined
  minHeight.value = Number.isFinite(parsedH) && parsedH > 0 ? Math.floor(parsedH) : undefined
}, { debounce: 350 })

watch([
  search,
  selectedSource,
  selectedCategory,
  selectedTags,
  excludedTags,
  tagMatchMode,
  selectedAuthors,
  selectedOrientation,
  selectedResolution,
  minWidth,
  minHeight,
  selectedExtensions,
  showFavorites,
  showUntagged,
  showUnattributed,
  showMultiFile,
  showMissing,
  showDuplicates,
], () => {
  if (isApplyingRouteQuery) return
  selectedIds.value = []
  void resetTimelineWindow({ year: cursorYear.value, month: cursorMonth.value })
  void replaceRouteQuery()
}, { deep: true })

watch([viewMode, density, cleanMode], () => {
  if (isApplyingRouteQuery) return
  void replaceRouteQuery()
})

watch(timelineMonthGroups, () => {
  void nextTick(observeTimelineMonths)
}, { deep: true })

watch(allItemIds, () => {
  const currentIds = new Set(allItemIds.value)
  selectedIds.value = selectedIds.value.filter(id => currentIds.has(id))
})

useIntersectionObserver(loadMoreTrigger, ([entry]) => {
  if (entry?.isIntersecting) {
    void loadMoreTimeline()
  }
}, {
  rootMargin: '900px 0px',
})

onMounted(() => {
  void resetTimelineWindow(routeHasCursor.value
    ? { year: cursorYear.value, month: cursorMonth.value }
    : undefined)
})

onBeforeUnmount(() => {
  if (routeReplaceTimer) clearTimeout(routeReplaceTimer)
  monthObserver?.disconnect()
})
</script>

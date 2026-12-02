<template>
  <USlideover
    v-model:open="open"
    :title="t('gallery.filterDrawer.title')"
    :description="t('gallery.filterDrawer.description')"
    :ui="{ content: 'max-w-md' }"
  >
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
                :aria-pressed="!selectedOrientation"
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
                :aria-pressed="selectedOrientation === opt.value"
                @click="emit('toggleOrientation', opt.value)"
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
                :aria-pressed="!selectedResolution"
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
                :aria-pressed="selectedResolution === preset.value"
                @click="emit('toggleResolution', preset.value)"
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
                :aria-pressed="selectedExtensions.includes(ext)"
                @click="emit('toggleExtension', ext)"
              >
                {{ ext }}
              </button>
            </div>
          </UFormField>

          <UFormField :label="t('gallery.filterDrawer.rating')">
            <div class="flex flex-wrap gap-1.5">
              <button
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': !selectedRating }"
                :aria-pressed="!selectedRating"
                @click="selectedRating = ''"
              >
                {{ t('common.all') }}
              </button>
              <button
                v-for="opt in ratingOptions"
                :key="opt.value"
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': selectedRating === opt.value }"
                :aria-pressed="selectedRating === opt.value"
                @click="emit('toggleRating', opt.value)"
              >
                <span>{{ opt.label }}</span>
              </button>
            </div>
          </UFormField>
        </section>

        <!-- 2. Tags & Authors -->
        <section class="filter-section">
          <h3 class="filter-section-title">{{ t('gallery.filterDrawer.tagsAuthors') }}</h3>

          <UFormField :label="t('gallery.filterDrawer.includeTags')">
            <div class="space-y-2">
              <FilterEntityPicker
                v-model="selectedTags"
                v-model:search-term="includeTagSearch"
                :options="includeTagOptions"
                :resolve-option="resolveTagOption"
                :loading="includeTagLoading"
                :placeholder="t('gallery.selection.searchTags')"
                variant="include"
              />
              <div class="segmented-control w-full">
                <button
                  type="button"
                  class="flex-1"
                  :class="tagMatchMode === 'all' ? 'segmented-control-on' : ''"
                  :aria-pressed="tagMatchMode === 'all'"
                  @click="tagMatchMode = 'all'"
                >
                  {{ t('gallery.filterDrawer.matchAll') }}
                </button>
                <button
                  type="button"
                  class="flex-1"
                  :class="tagMatchMode === 'any' ? 'segmented-control-on' : ''"
                  :aria-pressed="tagMatchMode === 'any'"
                  @click="tagMatchMode = 'any'"
                >
                  {{ t('gallery.filterDrawer.matchAny') }}
                </button>
              </div>
            </div>
          </UFormField>

          <UFormField :label="t('gallery.filterDrawer.excludeTags')">
            <FilterEntityPicker
              v-model="excludedTags"
              v-model:search-term="excludeTagSearch"
              :options="excludeTagOptions"
              :resolve-option="resolveTagOption"
              :loading="excludeTagLoading"
              :placeholder="t('gallery.filterDrawer.searchExcludeTags')"
              variant="exclude"
            />
          </UFormField>

          <UFormField :label="t('gallery.filterDrawer.tagCategory')">
            <USelect v-model="selectedCategory" :items="categoryOptions" class="w-full" />
          </UFormField>

          <UFormField :label="t('gallery.filterDrawer.tagSource')">
            <div class="flex flex-wrap gap-1.5">
              <button
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': !selectedTagSource }"
                :aria-pressed="!selectedTagSource"
                @click="selectedTagSource = ''"
              >
                {{ t('common.all') }}
              </button>
              <button
                v-for="opt in tagSourceOptions"
                :key="opt.value"
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': selectedTagSource === opt.value }"
                :aria-pressed="selectedTagSource === opt.value"
                @click="emit('toggleTagSource', opt.value)"
              >
                <span>{{ opt.label }}</span>
              </button>
            </div>
          </UFormField>

          <UFormField :label="t('gallery.filterDrawer.authors')">
            <FilterEntityPicker
              v-model="selectedAuthors"
              v-model:search-term="authorSearch"
              :options="authorPickerOptions"
              :resolve-option="resolveAuthorOption"
              :loading="authorLoading"
              :placeholder="t('gallery.selection.searchAuthors')"
              variant="author"
            />
          </UFormField>
        </section>

        <!-- 3. Library Health -->
        <section class="filter-section">
          <h3 class="filter-section-title">{{ t('gallery.filterDrawer.libraryHealth') }}</h3>
          <div class="space-y-2">
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showFavorites }" :aria-pressed="showFavorites" @click="showFavorites = !showFavorites">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-star" class="h-4 w-4" /> {{ t('gallery.quick.favorites') }}</span>
              <UIcon v-if="showFavorites" name="i-heroicons-check" class="h-4 w-4" />
            </button>
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showUntagged }" :aria-pressed="showUntagged" @click="showUntagged = !showUntagged">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-tag" class="h-4 w-4" /> {{ t('gallery.quick.untagged') }}</span>
              <UIcon v-if="showUntagged" name="i-heroicons-check" class="h-4 w-4" />
            </button>
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showNotAutoTagged }" :aria-pressed="showNotAutoTagged" @click="showNotAutoTagged = !showNotAutoTagged">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-sparkles" class="h-4 w-4" /> {{ t('gallery.chips.notAutoTagged') }}</span>
              <UIcon v-if="showNotAutoTagged" name="i-heroicons-check" class="h-4 w-4" />
            </button>
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showUnattributed }" :aria-pressed="showUnattributed" @click="showUnattributed = !showUnattributed">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-user" class="h-4 w-4" /> {{ t('gallery.chips.unattributed') }}</span>
              <UIcon v-if="showUnattributed" name="i-heroicons-check" class="h-4 w-4" />
            </button>
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showMultiFile }" :aria-pressed="showMultiFile" @click="showMultiFile = !showMultiFile">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-square-2-stack" class="h-4 w-4" /> {{ t('gallery.filterDrawer.multiFileSets') }}</span>
              <UIcon v-if="showMultiFile" name="i-heroicons-check" class="h-4 w-4" />
            </button>
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showMissing }" :aria-pressed="showMissing" @click="showMissing = !showMissing">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-exclamation-triangle" class="h-4 w-4" /> {{ t('gallery.filterDrawer.missingFiles') }}</span>
              <UIcon v-if="showMissing" name="i-heroicons-check" class="h-4 w-4" />
            </button>
            <button type="button" class="filter-toggle w-full justify-between" :class="{ 'filter-toggle-on': showDuplicates }" :aria-pressed="showDuplicates" @click="showDuplicates = !showDuplicates">
              <span class="inline-flex items-center gap-2"><UIcon name="i-heroicons-document-duplicate" class="h-4 w-4" /> {{ t('gallery.chips.duplicates') }}</span>
              <UIcon v-if="showDuplicates" name="i-heroicons-check" class="h-4 w-4" />
            </button>
          </div>

          <UFormField :label="t('gallery.filterDrawer.pixivSyncStatus')" class="mt-3">
            <div class="flex flex-wrap gap-1.5">
              <button
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': !selectedPixivSyncStatus }"
                :aria-pressed="!selectedPixivSyncStatus"
                @click="selectedPixivSyncStatus = ''"
              >
                {{ t('common.all') }}
              </button>
              <button
                v-for="opt in pixivSyncStatusOptions"
                :key="opt.value"
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': selectedPixivSyncStatus === opt.value }"
                :aria-pressed="selectedPixivSyncStatus === opt.value"
                @click="emit('togglePixivSyncStatus', opt.value)"
              >
                <span>{{ opt.label }}</span>
              </button>
            </div>
          </UFormField>
        </section>
      </div>
    </template>
    <template #footer>
      <div class="flex w-full justify-between gap-2">
        <UButton :label="t('common.clearAll')" color="neutral" variant="outline" @click="() => { emit('clear') }" />
        <UButton :label="t('common.close')" color="primary" @click="() => { open = false }" />
      </div>
    </template>
  </USlideover>
</template>

<script setup lang="ts">
import type { FilterPickerOption } from '~/components/illustration/FilterEntityPicker.vue'
import type { GalleryOrientation, GalleryPixivSyncStatus, GalleryRating, GalleryResolutionPreset, GalleryTagSource } from '~/composables/useGalleryFilters'

interface SelectOption {
  label: string
  value: string
}

interface OrientationOption {
  value: Exclude<GalleryOrientation, ''>
  label: string
  icon: string
}

interface ResolutionPresetOption {
  value: Exclude<GalleryResolutionPreset, ''>
  label: string
}

interface RatingOption {
  value: Exclude<GalleryRating, ''>
  label: string
}

interface PixivSyncOption {
  value: Exclude<GalleryPixivSyncStatus, ''>
  label: string
}

interface TagSourceOption {
  value: Exclude<GalleryTagSource, ''>
  label: string
}

defineProps<{
  orientationOptions: OrientationOption[]
  resolutionPresets: ResolutionPresetOption[]
  ratingOptions: RatingOption[]
  pixivSyncStatusOptions: PixivSyncOption[]
  tagSourceOptions: TagSourceOption[]
  extensionOptions: string[]
  categoryOptions: SelectOption[]
  includeTagOptions: FilterPickerOption[]
  excludeTagOptions: FilterPickerOption[]
  authorPickerOptions: FilterPickerOption[]
  resolveTagOption: (id: string) => FilterPickerOption
  resolveAuthorOption: (id: string) => FilterPickerOption
  includeTagLoading?: boolean
  excludeTagLoading?: boolean
  authorLoading?: boolean
  selectedExtensions: string[]
}>()

const emit = defineEmits<{
  toggleOrientation: [value: Exclude<GalleryOrientation, ''>]
  toggleResolution: [value: Exclude<GalleryResolutionPreset, ''>]
  toggleRating: [value: Exclude<GalleryRating, ''>]
  togglePixivSyncStatus: [value: Exclude<GalleryPixivSyncStatus, ''>]
  toggleTagSource: [value: Exclude<GalleryTagSource, ''>]
  toggleExtension: [ext: string]
  clear: []
}>()

const { t } = useI18n()

const open = defineModel<boolean>('open', { required: true })
const selectedOrientation = defineModel<GalleryOrientation>('selectedOrientation', { required: true })
const selectedResolution = defineModel<GalleryResolutionPreset>('selectedResolution', { required: true })
const selectedRating = defineModel<GalleryRating>('selectedRating', { required: true })
const selectedPixivSyncStatus = defineModel<GalleryPixivSyncStatus>('selectedPixivSyncStatus', { required: true })
const selectedTagSource = defineModel<GalleryTagSource>('selectedTagSource', { required: true })
const minWidthInput = defineModel<string>('minWidthInput', { required: true })
const minHeightInput = defineModel<string>('minHeightInput', { required: true })
const selectedTags = defineModel<string[]>('selectedTags', { required: true })
const excludedTags = defineModel<string[]>('excludedTags', { required: true })
const tagMatchMode = defineModel<'all' | 'any'>('tagMatchMode', { required: true })
const selectedCategory = defineModel<string>('selectedCategory', { required: true })
const selectedAuthors = defineModel<string[]>('selectedAuthors', { required: true })
const includeTagSearch = defineModel<string>('includeTagSearch', { required: true })
const excludeTagSearch = defineModel<string>('excludeTagSearch', { required: true })
const authorSearch = defineModel<string>('authorSearch', { required: true })
const showFavorites = defineModel<boolean>('showFavorites', { required: true })
const showUntagged = defineModel<boolean>('showUntagged', { required: true })
const showNotAutoTagged = defineModel<boolean>('showNotAutoTagged', { required: true })
const showUnattributed = defineModel<boolean>('showUnattributed', { required: true })
const showMultiFile = defineModel<boolean>('showMultiFile', { required: true })
const showMissing = defineModel<boolean>('showMissing', { required: true })
const showDuplicates = defineModel<boolean>('showDuplicates', { required: true })
</script>

<template>
  <article
    class="timeline-tile group"
    :class="[
      layout === 'justified' ? 'timeline-tile-justified' : spanClass,
      selected ? 'timeline-tile-selected' : '',
      hasBottomOverlay ? 'timeline-tile-has-overlay' : '',
    ]"
    :style="tileStyle"
  >
    <button
      type="button"
      class="timeline-tile-media image-tile"
      :class="layout === 'justified' ? '' : aspectClass"
      @click="openTile"
      @touchstart.passive="startLongPress"
      @touchend="cancelLongPress"
      @touchcancel="cancelLongPress"
    >
      <img
        v-if="item.mainFile && !imageError"
        :src="`/api/images/${item.mainFile.id}/thumbnail`"
        :alt="item.id"
        class="h-full w-full object-cover transition-opacity duration-200"
        :class="imageLoaded ? 'opacity-100' : 'opacity-0'"
        loading="lazy"
        decoding="async"
        @load="imageLoaded = true"
        @error="imageError = true"
      >
      <div v-else class="flex h-full flex-col items-center justify-center gap-1" style="color: var(--app-muted);">
        <UIcon :name="imageError ? 'i-heroicons-exclamation-triangle' : 'i-heroicons-photo'" class="h-7 w-7 opacity-60" />
        <span v-if="imageError" class="text-[10px] font-medium">{{ t('gallery.tile.unavailable') }}</span>
      </div>
    </button>

    <div
      v-if="hasBottomOverlay"
      class="pointer-events-none absolute inset-x-0 bottom-0 z-10 flex items-end justify-between gap-2 p-2"
    >
      <div class="flex min-w-0 flex-wrap gap-1">
        <span v-if="isDuplicate" class="timeline-tile-badge timeline-tile-badge-warning">
          {{ t('gallery.tile.duplicate') }}
        </span>
        <button
          v-for="tag in visibleTags.slice(0, maxTileTags)"
          :key="tag.id"
          type="button"
          class="pointer-events-auto timeline-tile-badge inline-flex cursor-pointer items-center gap-1 transition hover:bg-black/80"
          :class="`timeline-tile-badge-${normalizeTagSource(tag.source)}`"
          :title="`${formatTagDisplayName(tag, locale, prefs.tagDisplayFormat)} · ${t(`tagSources.${normalizeTagSource(tag.source)}Full`)} · ${t('gallery.tile.filterByTag')}`"
          @click.stop="$emit('filterTag', tag.id, tag)"
        >
          <span class="timeline-tile-source-dot" :class="`timeline-tile-source-dot-${normalizeTagSource(tag.source)}`" />
          <span class="truncate">{{ formatTagDisplayName(tag, locale, prefs.tagDisplayFormat) }}</span>
        </button>
        <span v-if="overflowTagCount > 0" class="timeline-tile-badge">
          +{{ overflowTagCount }}
        </span>
      </div>
      <UIcon
        v-if="item.isFavorite"
        name="i-heroicons-star-solid"
        class="h-4 w-4 shrink-0 text-amber-300 drop-shadow"
      />
    </div>

    <div
      class="pointer-events-none absolute inset-x-0 top-0 z-10 flex items-start justify-between p-2 transition"
      :class="selected ? 'opacity-100' : 'opacity-100 sm:opacity-0 sm:group-hover:opacity-100 sm:group-focus-within:opacity-100'"
    >
      <button
        type="button"
        class="pointer-events-auto timeline-tile-icon"
        :class="selected ? 'timeline-tile-icon-on' : ''"
        :aria-pressed="selected"
        :aria-label="t('gallery.tile.toggleSelect')"
        @click.stop="$emit('toggleSelect', item, $event)"
      >
        <UIcon :name="selected ? 'i-heroicons-check' : 'i-heroicons-plus'" class="h-4 w-4" />
      </button>
      <button
        type="button"
        class="pointer-events-auto timeline-tile-icon"
        :class="item.isFavorite ? 'timeline-tile-icon-favorite' : ''"
        :aria-pressed="item.isFavorite"
        :aria-label="t('gallery.tile.toggleFavorite')"
        @click.stop="$emit('toggleFavorite', item)"
      >
        <UIcon :name="item.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'" class="h-4 w-4" />
      </button>
    </div>
  </article>
</template>

<script setup lang="ts">
import type { CSSProperties } from 'vue'
import type { IllustrationTimelineItemDto, IllustrationTimelineTagDto } from '~/types/api'
import { normalizeTagSource } from '~/composables/useTagDisplayPrefs'
import { formatTagDisplayName } from '~/utils/tagDisplay'

const props = defineProps<{
  item: IllustrationTimelineItemDto
  selected?: boolean
  isDuplicate?: boolean
  cleanMode?: boolean
  density?: 'comfortable' | 'dense'
  layout?: 'grid' | 'justified'
  tileStyle?: CSSProperties
}>()

const emit = defineEmits<{
  open: [item: IllustrationTimelineItemDto]
  toggleSelect: [item: IllustrationTimelineItemDto, event?: MouseEvent]
  toggleFavorite: [item: IllustrationTimelineItemDto]
  filterTag: [tagId: string, tag?: IllustrationTimelineTagDto]
}>()

const { t, locale } = useI18n()
const { allSourcesVisible, filterVisibleTags } = useTagDisplayPrefs()
const { prefs } = useUserPrefs()

const maxTileTags = computed(() =>
  props.density === 'dense' ? Math.min(1, prefs.value.tileMaxTags) : prefs.value.tileMaxTags,
)

let longPressTimer: ReturnType<typeof setTimeout> | undefined
const suppressOpen = ref(false)
const imageLoaded = ref(false)
const imageError = ref(false)
const visibleTags = computed(() => filterVisibleTags(props.item.tags))
const overflowTagCount = computed(() => {
  const shown = Math.min(visibleTags.value.length, maxTileTags.value)
  if (allSourcesVisible.value && typeof props.item.totalTagCount === 'number') {
    return Math.max(0, props.item.totalTagCount - shown)
  }
  return Math.max(0, visibleTags.value.length - shown)
})
const hasBottomOverlay = computed(() =>
  !props.cleanMode && (Boolean(props.isDuplicate) || visibleTags.value.length > 0 || props.item.isFavorite),
)

watch(() => props.item.mainFile?.id, () => {
  imageLoaded.value = false
  imageError.value = false
})

const ratio = computed(() => props.item.mainFile?.aspectRatio || (
  props.item.mainFile?.width && props.item.mainFile?.height
    ? props.item.mainFile.width / props.item.mainFile.height
    : 1
))

const aspectClass = computed(() => {
  if (props.layout === 'justified') return ''
  if (props.density === 'dense') return 'aspect-square'
  if (ratio.value >= 1.45) return 'aspect-[16/9]'
  if (ratio.value <= 0.72) return 'aspect-[3/4]'
  return 'aspect-square'
})

const spanClass = computed(() => {
  if (props.layout === 'justified') return ''
  if (props.density === 'dense') return ''
  if (ratio.value >= 1.65) return 'sm:col-span-2'
  if (ratio.value <= 0.58) return 'row-span-2'
  return ''
})

function openTile() {
  if (suppressOpen.value) {
    suppressOpen.value = false
    return
  }
  emit('open', props.item)
}

function startLongPress() {
  longPressTimer = setTimeout(() => {
    suppressOpen.value = true
    emit('toggleSelect', props.item)
  }, 420)
}

function cancelLongPress() {
  if (longPressTimer) clearTimeout(longPressTimer)
}
</script>

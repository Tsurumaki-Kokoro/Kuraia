<template>
  <div
    ref="containerRef"
    class="justified-gallery"
    :style="{ '--justified-gap': `${layout.gap}px` }"
  >
    <div v-if="rows.length" class="justified-gallery-rows">
      <div
        v-for="(row, rowIndex) in rows"
        :key="`${rowIndex}-${row.height}-${row.items.length}`"
        class="justified-gallery-row"
        :class="row.isLast ? 'justified-gallery-row-last' : ''"
        :style="{ height: `${row.height}px` }"
      >
        <TimelineTile
          v-for="entry in row.items"
          :key="entry.item.id"
          :item="entry.item"
          layout="justified"
          :tile-style="tileStyle(entry)"
          :density="density"
          :clean-mode="cleanMode"
          :selected="selectedIds.has(entry.item.id)"
          :is-duplicate="duplicateIds.has(entry.item.id)"
          @open="$emit('open', $event)"
          @toggle-select="(item, event) => $emit('toggleSelect', item, event)"
          @toggle-favorite="$emit('toggleFavorite', $event)"
          @filter-tag="$emit('filterTag', $event)"
        />
      </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { CSSProperties } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import type { IllustrationTimelineItemDto } from '~/types/api'
import type { JustifiedRowItem } from '~/utils/justifiedRows'
import { buildJustifiedRows } from '~/utils/justifiedRows'

type Density = 'comfortable' | 'dense'

const props = withDefaults(defineProps<{
  items: IllustrationTimelineItemDto[]
  density?: Density
  cleanMode?: boolean
  selectedIds?: ReadonlySet<string>
  duplicateIds?: ReadonlySet<string>
}>(), {
  density: 'comfortable',
  cleanMode: false,
  selectedIds: () => new Set<string>(),
  duplicateIds: () => new Set<string>(),
})

defineEmits<{
  open: [item: IllustrationTimelineItemDto]
  toggleSelect: [item: IllustrationTimelineItemDto, event?: MouseEvent]
  toggleFavorite: [item: IllustrationTimelineItemDto]
  filterTag: [tagId: string]
}>()

const containerRef = ref<HTMLElement | null>(null)
const containerWidth = ref(0)

const layout = computed(() => {
  const width = containerWidth.value
  const isMobile = width > 0 && width < 640
  const isTablet = width >= 640 && width < 920

  if (props.density === 'dense') {
    const targetRowHeight = isMobile ? 112 : isTablet ? 132 : 146
    return {
      targetRowHeight,
      maxRowHeight: Math.round(targetRowHeight * 1.34),
      gap: isMobile ? 2 : 3,
    }
  }

  const targetRowHeight = isMobile ? 136 : isTablet ? 172 : 208
  return {
    targetRowHeight,
    maxRowHeight: Math.round(targetRowHeight * 1.32),
    gap: isMobile ? 3 : 4,
  }
})

const rows = computed(() => buildJustifiedRows(props.items, {
  containerWidth: containerWidth.value,
  targetRowHeight: layout.value.targetRowHeight,
  maxRowHeight: layout.value.maxRowHeight,
  gap: layout.value.gap,
}))

useResizeObserver(containerRef, ([entry]) => {
  containerWidth.value = Math.floor(entry?.contentRect.width ?? 0)
})

onMounted(() => {
  containerWidth.value = Math.floor(containerRef.value?.clientWidth ?? 0)
})

function tileStyle(entry: JustifiedRowItem<IllustrationTimelineItemDto>): CSSProperties {
  return {
    width: `${entry.width}px`,
    height: `${entry.height}px`,
    flexBasis: `${entry.width}px`,
  }
}
</script>

<template>
  <div
    ref="containerRef"
    class="justified-gallery relative w-full"
    :style="{ '--justified-gap': `${layout.gap}px`, height: `${totalHeight}px` }"
  >
    <div
      v-if="visibleRows.length"
      class="w-full"
      :style="{ transform: `translateY(${topOffset}px)` }"
    >
      <template v-for="row in visibleRows" :key="row.key">
        <div
          v-if="row.type === 'month-header'"
          class="gallery-month-header flex items-end"
          :style="{ height: `${row.height}px` }"
        >
          <h2>{{ row.label }}</h2>
        </div>

        <div
          v-else-if="row.type === 'day-header'"
          class="gallery-day-header flex items-center"
          :style="{ height: `${row.height}px` }"
        >
          <h3>{{ row.label }}</h3>
          <span class="gallery-day-count">{{ row.count }}</span>
        </div>

        <div
          v-else
          class="justified-gallery-row"
          :class="row.isLast ? 'justified-gallery-row-last' : ''"
          :style="{ height: `${row.height}px`, marginBottom: `${row.bottomMargin}px` }"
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
            @filter-tag="(tagId, tag) => $emit('filterTag', tagId, tag)"
          />
        </div>
      </template>
    </div>
  </div>
</template>

<script setup lang="ts">
import type { CSSProperties } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import type {
  IllustrationTimelineDayDto,
  IllustrationTimelineItemDto,
  IllustrationTimelineTagDto,
} from '~/types/api'
import type { JustifiedRowItem } from '~/utils/justifiedRows'
import { buildJustifiedRows } from '~/utils/justifiedRows'
import { formatDateShort } from '~/utils/format'

export interface VirtualTimelineMonthGroup {
  key: string
  year: number
  month: number
  label: string
  days: IllustrationTimelineDayDto[]
}

type Density = 'comfortable' | 'dense'

type VirtualRow =
  | {
      type: 'month-header'
      key: string
      monthKey: string
      label: string
      height: number
      offset: number
    }
  | {
      type: 'day-header'
      key: string
      monthKey: string
      label: string
      count: number
      height: number
      offset: number
    }
  | {
      type: 'image-row'
      key: string
      monthKey: string
      items: JustifiedRowItem<IllustrationTimelineItemDto>[]
      height: number
      bottomMargin: number
      isLast: boolean
      offset: number
    }

const props = withDefaults(defineProps<{
  viewMode: 'timeline' | 'mosaic'
  monthGroups: VirtualTimelineMonthGroup[]
  allItems: IllustrationTimelineItemDto[]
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

const emit = defineEmits<{
  open: [item: IllustrationTimelineItemDto]
  toggleSelect: [item: IllustrationTimelineItemDto, event?: MouseEvent]
  toggleFavorite: [item: IllustrationTimelineItemDto]
  filterTag: [tagId: string, tag?: IllustrationTimelineTagDto]
  activeMonthChange: [monthKey: string]
  nearTop: [direction: 'up' | 'down']
  nearBottom: []
}>()

const containerRef = ref<HTMLElement | null>(null)
const containerWidth = ref(0)
const scrollTop = ref(0)
const viewportHeight = ref(900)
const containerOffsetTop = ref(0)

let scrollEl: HTMLElement | null = null
let rafId: number | null = null
let lastScrollTop = 0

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

const virtualModel = computed(() => {
  const rows: VirtualRow[] = []
  const monthStartOffset = new Map<string, number>()
  const width = containerWidth.value
  if (width <= 0) {
    return { rows, totalHeight: 0, monthStartOffset }
  }

  let offset = 0
  const rowGap = layout.value.gap

  if (props.viewMode === 'mosaic') {
    const built = buildJustifiedRows(props.allItems, {
      containerWidth: width,
      targetRowHeight: layout.value.targetRowHeight,
      maxRowHeight: layout.value.maxRowHeight,
      gap: rowGap,
    })

    for (let idx = 0; idx < built.length; idx++) {
      const row = built[idx]!
      const bottomMargin = idx < built.length - 1 ? rowGap : 0
      const itemMonthKey = row.items[0]?.item.createdAt
        ? row.items[0].item.createdAt.slice(0, 7)
        : ''

      rows.push({
        type: 'image-row',
        key: `mosaic-${idx}-${row.items[0]?.item.id ?? idx}`,
        monthKey: itemMonthKey,
        items: row.items,
        height: row.height,
        bottomMargin,
        isLast: row.isLast,
        offset,
      })
      offset += row.height + bottomMargin
    }

    return { rows, totalHeight: offset, monthStartOffset }
  }

  const monthHeaderHeight = 42
  const dayHeaderHeight = 32
  const daySpacing = 22
  const monthSpacing = 32

  for (let mIdx = 0; mIdx < props.monthGroups.length; mIdx++) {
    const monthGroup = props.monthGroups[mIdx]!
    monthStartOffset.set(monthGroup.key, offset)

    rows.push({
      type: 'month-header',
      key: `month-${monthGroup.key}`,
      monthKey: monthGroup.key,
      label: monthGroup.label,
      height: monthHeaderHeight,
      offset,
    })
    offset += monthHeaderHeight

    for (let dIdx = 0; dIdx < monthGroup.days.length; dIdx++) {
      const day = monthGroup.days[dIdx]!
      rows.push({
        type: 'day-header',
        key: `day-${day.day}`,
        monthKey: monthGroup.key,
        label: formatDateShort(day.day),
        count: day.list.length,
        height: dayHeaderHeight,
        offset,
      })
      offset += dayHeaderHeight

      const built = buildJustifiedRows(day.list, {
        containerWidth: width,
        targetRowHeight: layout.value.targetRowHeight,
        maxRowHeight: layout.value.maxRowHeight,
        gap: rowGap,
      })

      for (let rIdx = 0; rIdx < built.length; rIdx++) {
        const row = built[rIdx]!
        const isLastInDay = rIdx === built.length - 1
        const isLastDayInMonth = dIdx === monthGroup.days.length - 1
        const isLastMonth = mIdx === props.monthGroups.length - 1
        const bottomMargin = !isLastInDay
          ? rowGap
          : !isLastDayInMonth
            ? daySpacing
            : !isLastMonth
              ? monthSpacing
              : 0

        rows.push({
          type: 'image-row',
          key: `row-${day.day}-${rIdx}-${row.items[0]?.item.id ?? rIdx}`,
          monthKey: monthGroup.key,
          items: row.items,
          height: row.height,
          bottomMargin,
          isLast: row.isLast,
          offset,
        })
        offset += row.height + bottomMargin
      }
    }
  }

  return { rows, totalHeight: offset, monthStartOffset }
})

const totalHeight = computed(() => virtualModel.value.totalHeight)

function findStartIndex(rows: VirtualRow[], targetY: number): number {
  let low = 0
  let high = rows.length - 1
  let result = 0
  while (low <= high) {
    const mid = (low + high) >>> 1
    const row = rows[mid]!
    const rowEnd = row.offset + row.height + (row.type === 'image-row' ? row.bottomMargin : 0)
    if (rowEnd >= targetY) {
      result = mid
      high = mid - 1
    } else {
      low = mid + 1
    }
  }
  return result
}

const visibleRange = computed(() => {
  const rows = virtualModel.value.rows
  if (!rows.length) {
    return { start: 0, end: -1, topOffset: 0 }
  }

  const overscan = 750
  const relativeScroll = Math.max(0, scrollTop.value - containerOffsetTop.value)
  const minY = Math.max(0, relativeScroll - overscan)
  const maxY = relativeScroll + viewportHeight.value + overscan

  const start = findStartIndex(rows, minY)
  let end = start
  while (end < rows.length - 1 && rows[end]!.offset <= maxY) {
    end++
  }

  return {
    start,
    end,
    topOffset: rows[start]?.offset ?? 0,
  }
})

const visibleRows = computed(() => {
  const { start, end } = visibleRange.value
  if (end < start) return []
  return virtualModel.value.rows.slice(start, end + 1)
})

const topOffset = computed(() => visibleRange.value.topOffset)

function measureContainerOffset() {
  if (!containerRef.value || !scrollEl) return
  const containerRect = containerRef.value.getBoundingClientRect()
  const scrollRect = scrollEl.getBoundingClientRect()
  containerOffsetTop.value = containerRect.top - scrollRect.top + scrollEl.scrollTop
}

function updateScrollMetrics() {
  if (!scrollEl) return
  measureContainerOffset()
  const currentScrollTop = scrollEl.scrollTop
  const currentHeight = scrollEl.clientHeight
  const currentScrollHeight = scrollEl.scrollHeight

  const direction: 'up' | 'down' = currentScrollTop < lastScrollTop ? 'up' : 'down'
  lastScrollTop = currentScrollTop

  scrollTop.value = currentScrollTop
  viewportHeight.value = currentHeight || 900

  // Determine active month via binary search on virtualRows
  const rows = virtualModel.value.rows
  if (rows.length) {
    const probeY = Math.max(0, currentScrollTop - containerOffsetTop.value + 128)
    const idx = findStartIndex(rows, probeY)
    const activeRow = rows[idx]
    if (activeRow?.monthKey) {
      emit('activeMonthChange', activeRow.monthKey)
    }
  }

  if (currentScrollTop < 350 && direction === 'up') {
    emit('nearTop', direction)
  }
  if (currentScrollHeight - (currentScrollTop + currentHeight) < 600) {
    emit('nearBottom')
  }
}

function handleScroll() {
  if (rafId !== null) return
  rafId = window.requestAnimationFrame(() => {
    rafId = null
    updateScrollMetrics()
  })
}

useResizeObserver(containerRef, ([entry]) => {
  containerWidth.value = Math.floor(entry?.contentRect.width ?? 0)
  nextTick(updateScrollMetrics)
})

onMounted(() => {
  containerWidth.value = Math.floor(containerRef.value?.clientWidth ?? 0)
  scrollEl = document.getElementById('app-scroll-container')
  if (scrollEl) {
    lastScrollTop = scrollEl.scrollTop
    scrollEl.addEventListener('scroll', handleScroll, { passive: true })
    updateScrollMetrics()
  }
})

onBeforeUnmount(() => {
  if (scrollEl) {
    scrollEl.removeEventListener('scroll', handleScroll)
  }
  if (rafId !== null) {
    window.cancelAnimationFrame(rafId)
  }
})

watch(() => props.monthGroups.length, () => {
  nextTick(measureContainerOffset)
})

function tileStyle(entry: JustifiedRowItem<IllustrationTimelineItemDto>): CSSProperties {
  return {
    width: `${entry.width}px`,
    height: `${entry.height}px`,
    flexBasis: `${entry.width}px`,
  }
}

function getTotalHeight(): number {
  return totalHeight.value
}

function getScrollContainer(): HTMLElement | null {
  return scrollEl
}

function scrollToMonth(monthKey: string): boolean {
  const offset = virtualModel.value.monthStartOffset.get(monthKey)
  if (offset === undefined || !scrollEl) return false
  measureContainerOffset()
  scrollEl.scrollTo({
    top: Math.max(0, containerOffsetTop.value + offset - 8),
    behavior: 'smooth',
  })
  return true
}

defineExpose({
  getTotalHeight,
  getScrollContainer,
  scrollToMonth,
})
</script>

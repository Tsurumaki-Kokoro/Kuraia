<template>
  <aside ref="railRef" class="gallery-rail">
    <div
      v-if="hoveredTooltip"
      class="gallery-rail-tooltip"
      :style="{ top: `${hoveredTooltip.top}px` }"
    >
      {{ hoveredTooltip.label }}
    </div>
    <div class="gallery-rail-track">
      <div v-for="year in years" :key="year.year" class="gallery-rail-year">
        <button
          type="button"
          :class="activeYear === year.year ? 'gallery-rail-year-on' : ''"
          @click="emit('jump', year.year, year.months[0]?.month ?? 1)"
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
              activeMonthKey === formatMonthKey(year.year, month.month) ? 'gallery-rail-month-on' : '',
              loadedMonthKeys.has(formatMonthKey(year.year, month.month)) ? 'gallery-rail-month-loaded' : '',
            ]"
            @click="emit('jump', year.year, month.month)"
            @mouseenter="showTooltip($event, `${year.year}-${String(month.month).padStart(2, '0')} · ${month.count}`)"
            @mouseleave="hideTooltip"
            @focus="showTooltip($event, `${year.year}-${String(month.month).padStart(2, '0')} · ${month.count}`)"
            @blur="hideTooltip"
          >
            <span class="gallery-rail-month-num">{{ String(month.month).padStart(2, '0') }}</span>
            <span class="gallery-rail-month-dot" />
          </button>
        </div>
      </div>
    </div>
  </aside>
</template>

<script setup lang="ts">
import type { IllustrationTimelineYearIndexDto } from '~/types/api'

defineProps<{
  years: IllustrationTimelineYearIndexDto[]
  activeYear?: number
  activeMonthKey: string
  loadedMonthKeys: Set<string>
}>()

const emit = defineEmits<{
  jump: [year: number, month: number]
}>()

const railRef = ref<HTMLElement | null>(null)
const hoveredTooltip = ref<{ label: string; top: number } | null>(null)

function formatMonthKey(year: number, month: number) {
  return `${year}-${String(month).padStart(2, '0')}`
}

function showTooltip(event: Event, label: string) {
  const target = event.currentTarget as HTMLElement | null
  const rail = railRef.value
  if (!target || !rail) return
  const targetRect = target.getBoundingClientRect()
  const railRect = rail.getBoundingClientRect()
  hoveredTooltip.value = {
    label,
    top: targetRect.top - railRect.top + targetRect.height / 2,
  }
}

function hideTooltip() {
  hoveredTooltip.value = null
}
</script>

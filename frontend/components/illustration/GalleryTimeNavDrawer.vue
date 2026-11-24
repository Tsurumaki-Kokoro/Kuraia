<template>
  <USlideover
    v-model:open="open"
    side="bottom"
    :title="t('gallery.timeNav.title')"
    :description="t('gallery.timeNav.description')"
  >
    <template #body>
      <div class="grid max-h-[60vh] gap-4 overflow-y-auto pb-3 sm:grid-cols-2">
        <section v-for="year in years" :key="year.year" class="rounded-lg border p-3" style="border-color: var(--app-border);">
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
              :class="{ 'tool-button-on': activeMonthKey === formatMonthKey(year.year, month.month) }"
              @click="selectMonth(year.year, month.month)"
            >
              {{ monthShort(month.month) }}
            </button>
          </div>
        </section>
      </div>
    </template>
  </USlideover>
</template>

<script setup lang="ts">
import type { IllustrationTimelineYearIndexDto } from '~/types/api'
import { getIntlLocale } from '~/utils/format'

defineProps<{
  years: IllustrationTimelineYearIndexDto[]
  activeMonthKey: string
}>()

const emit = defineEmits<{
  jump: [year: number, month: number]
}>()

const { t, locale } = useI18n()
const open = defineModel<boolean>('open', { required: true })

function formatMonthKey(year: number, month: number) {
  return `${year}-${String(month).padStart(2, '0')}`
}

function monthShort(month: number) {
  return new Intl.DateTimeFormat(getIntlLocale(locale.value), { month: 'short' }).format(new Date(2020, month - 1, 1))
}

function selectMonth(year: number, month: number) {
  emit('jump', year, month)
  open.value = false
}
</script>

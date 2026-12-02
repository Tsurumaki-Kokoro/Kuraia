<template>
  <div class="filter-picker">
    <!-- Selected items list -->
    <div v-if="resolvedSelected.length" class="filter-picker-selected">
      <div
        v-for="item in resolvedSelected"
        :key="item.value"
        class="filter-picker-selected-row"
        :class="variant === 'exclude' ? 'filter-picker-selected-row-exclude' : ''"
      >
        <div class="min-w-0 flex-1 flex items-center gap-1.5">
          <span v-if="variant === 'exclude'" class="font-mono text-[11px] font-bold opacity-75">-</span>
          <span class="truncate text-xs font-medium">{{ item.label }}</span>
          <span v-if="item.badge" class="filter-picker-badge shrink-0">{{ item.badge }}</span>
        </div>
        <button
          type="button"
          class="filter-picker-remove"
          :aria-label="`${t('gallery.filterDrawer.remove')} ${item.label}`"
          :title="t('gallery.filterDrawer.remove')"
          @click="removeItem(item.value)"
        >
          <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5" />
        </button>
      </div>
    </div>

    <!-- Search input -->
    <UInput
      v-model="searchTerm"
      icon="i-heroicons-magnifying-glass"
      size="sm"
      :placeholder="placeholder"
      :loading="loading"
      @keydown.enter.prevent="addFirstAvailable"
    >
      <template v-if="searchTerm" #trailing>
        <button
          type="button"
          class="inline-flex cursor-pointer items-center opacity-60 hover:opacity-100"
          :aria-label="t('common.clearAll')"
          @click="searchTerm = ''"
        >
          <UIcon name="i-heroicons-x-mark" class="h-3.5 w-3.5" />
        </button>
      </template>
    </UInput>

    <!-- Candidate list -->
    <div class="filter-picker-list flat-scroll" role="listbox" :aria-label="placeholder">
      <div v-if="loading && !options.length" class="space-y-1.5 p-2">
        <USkeleton v-for="n in 3" :key="n" class="h-7 rounded" />
      </div>
      <div v-else-if="!options.length" class="px-3 py-4 text-center text-xs" style="color: var(--app-muted);">
        {{ t('gallery.filterDrawer.noMatches') }}
      </div>
      <button
        v-for="option in options"
        v-else
        :key="option.value"
        type="button"
        role="option"
        :aria-selected="selectedSet.has(option.value)"
        class="filter-picker-row"
        :class="{ 'filter-picker-row-selected': selectedSet.has(option.value) }"
        @dblclick.prevent="addItem(option.value)"
      >
        <span class="min-w-0 flex-1 flex items-center gap-1.5 text-left">
          <span class="truncate text-xs font-medium">{{ option.label }}</span>
          <span v-if="option.badge" class="filter-picker-badge shrink-0">{{ option.badge }}</span>
        </span>
        <span class="flex shrink-0 items-center gap-1.5">
          <span v-if="option.meta" class="font-mono text-[10px]" style="color: var(--app-muted);">{{ option.meta }}</span>
          <span
            v-if="selectedSet.has(option.value)"
            class="inline-flex items-center gap-0.5 rounded px-1.5 py-0.5 text-[10px] font-semibold"
            style="background: color-mix(in srgb, var(--app-accent) 14%, transparent); color: var(--app-accent);"
          >
            <UIcon name="i-heroicons-check" class="h-3 w-3" />
          </span>
          <span
            v-else
            class="filter-picker-add-icon"
            :title="t('gallery.filterDrawer.add')"
            @click.stop="addItem(option.value)"
          >
            <UIcon name="i-heroicons-plus" class="h-3.5 w-3.5" />
          </span>
        </span>
      </button>
    </div>

    <p class="text-[11px]" style="color: var(--app-muted);">
      {{ t('gallery.filterDrawer.doubleClickHint') }}
    </p>
  </div>
</template>

<script setup lang="ts">
export interface FilterPickerOption {
  value: string
  label: string
  badge?: string
  meta?: string
}

const props = withDefaults(defineProps<{
  options: FilterPickerOption[]
  resolveOption: (id: string) => FilterPickerOption
  placeholder: string
  loading?: boolean
  variant?: 'include' | 'exclude' | 'author'
}>(), {
  loading: false,
  variant: 'include',
})

const modelValue = defineModel<string[]>({ required: true })
const searchTerm = defineModel<string>('searchTerm', { required: true })

const { t } = useI18n()

const selectedSet = computed(() => new Set(modelValue.value))

const resolvedSelected = computed(() =>
  modelValue.value.map(id => props.resolveOption(id)),
)

function addItem(id: string) {
  if (selectedSet.value.has(id)) return
  modelValue.value = [...modelValue.value, id]
}

function removeItem(id: string) {
  modelValue.value = modelValue.value.filter(item => item !== id)
}

function addFirstAvailable() {
  const first = props.options.find(opt => !selectedSet.value.has(opt.value))
  if (first) {
    addItem(first.value)
  }
}
</script>

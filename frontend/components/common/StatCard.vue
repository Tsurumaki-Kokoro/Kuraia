<template>
  <div class="flat-stat h-full">
    <div class="mb-2.5 flex items-center justify-between gap-2">
      <p class="section-label">{{ label }}</p>
      <UIcon :name="icon" class="h-4 w-4 shrink-0" :style="{ color: iconColor }" />
    </div>
    <p class="text-2xl font-bold tracking-tight tabular-nums" style="color: var(--app-ink);">
      {{ typeof value === 'number' ? value.toLocaleString() : value }}
    </p>
    <p v-if="description" class="mt-1 text-xs" style="color: var(--app-muted);">{{ description }}</p>
  </div>
</template>

<script setup lang="ts">
const props = defineProps<{
  icon: string
  label: string
  value: number | string
  color?: string
  description?: string
}>()

const iconColor = computed(() => {
  const map: Record<string, string> = {
    amber: 'var(--app-warning)',
    red: 'var(--app-danger)',
    orange: 'var(--app-accent-2)',
    green: 'var(--app-ok)',
    blue: 'var(--app-accent)',
  }
  return map[props.color || 'blue'] || 'var(--app-muted)'
})
</script>

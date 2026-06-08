<template>
  <div class="flat-stat h-full">
    <div class="mb-3 flex items-center justify-between">
      <p class="flat-kicker">{{ label }}</p>
      <UIcon :name="icon" class="h-4 w-4" :class="iconColor" />
    </div>
    <p class="text-2xl font-bold tracking-tight" style="color: var(--app-ink);">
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
    amber: 'text-amber-500',
    red: 'text-red-500',
    orange: 'text-orange-500',
    green: 'text-green-600',
    blue: 'text-blue-500',
  }
  return map[props.color || 'blue'] || 'text-neutral-400'
})
</script>

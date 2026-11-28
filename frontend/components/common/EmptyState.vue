<template>
  <div class="flat-empty flex flex-col items-center justify-center gap-3 px-6 py-12 text-center">
    <div class="flex h-10 w-10 items-center justify-center rounded-lg" style="background: var(--app-surface-sub);">
      <UIcon :name="icon" class="h-5 w-5" style="color: var(--app-muted);" />
    </div>
    <div class="space-y-1">
      <h3 class="text-sm font-semibold" style="color: var(--app-ink);">{{ title }}</h3>
      <p v-if="description" class="flat-muted text-sm" style="text-wrap: pretty;">{{ description }}</p>
    </div>
    <div v-if="$slots.actions" class="pt-1">
      <slot name="actions" />
    </div>
  </div>
</template>

<script setup lang="ts">
defineProps<{
  icon: string
  title: string
  description?: string
}>()
</script>

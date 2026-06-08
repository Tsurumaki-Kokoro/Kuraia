<template>
  <header class="flat-panel">
    <div class="flex flex-col gap-4 lg:flex-row lg:items-start lg:justify-between">
      <div class="max-w-2xl space-y-2">
        <p v-if="eyebrow" class="flat-kicker">{{ eyebrow }}</p>
        <h1 class="flat-title">{{ title }}</h1>
        <p v-if="description" class="flat-muted text-sm" style="text-wrap: pretty;">{{ description }}</p>
        <div v-if="$slots.meta" class="flex flex-wrap gap-1.5 pt-0.5">
          <slot name="meta" />
        </div>
      </div>

      <div v-if="$slots.actions" class="flex flex-wrap items-center gap-2 lg:shrink-0 lg:justify-end">
        <slot name="actions" />
      </div>
    </div>
  </header>
</template>

<script setup lang="ts">
defineProps<{
  title: string
  description?: string
  eyebrow?: string
}>()
</script>

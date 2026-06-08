<template>
  <section class="flat-panel-strong p-4 md:p-5">
    <div v-if="title || $slots.actions" class="mb-4 flex flex-col gap-2.5 md:flex-row md:items-start md:justify-between">
      <div class="space-y-0.5">
        <p v-if="eyebrow" class="flat-kicker">{{ eyebrow }}</p>
        <h2 v-if="title" class="text-[15px] font-semibold tracking-tight" style="color: var(--app-ink);">{{ title }}</h2>
        <p v-if="description" class="flat-muted text-sm" style="text-wrap: pretty;">{{ description }}</p>
      </div>

      <div v-if="$slots.actions" class="flex shrink-0 flex-wrap items-center gap-2">
        <slot name="actions" />
      </div>
    </div>

    <slot />
  </section>
</template>

<script setup lang="ts">
defineProps<{
  title?: string
  description?: string
  eyebrow?: string
}>()
</script>

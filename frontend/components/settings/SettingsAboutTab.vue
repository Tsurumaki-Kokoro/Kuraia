<template>
  <div class="space-y-4">
    <Panel :title="t('settings.about.title')" :eyebrow="t('settings.about.eyebrow')">
      <div class="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div class="flex items-start gap-3.5">
          <div
            class="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl"
            style="background: var(--app-accent);"
          >
            <UIcon name="i-heroicons-photo" class="h-6 w-6 text-white" />
          </div>
          <div>
            <h2 class="text-lg font-bold tracking-tight" style="color: var(--app-ink);">Illustration Manager</h2>
            <p class="mt-0.5 text-sm" style="color: var(--app-muted);">{{ t('settings.about.tagline') }}</p>
            <div class="mt-2 flex flex-wrap gap-1.5">
              <UBadge :label="`v${settings?.system.appVersion || '1.0.0'}`" color="primary" variant="soft" size="xs" />
              <UBadge label=".NET 10 + EF Core" color="neutral" variant="soft" size="xs" />
              <UBadge label="Nuxt 4 + Nuxt UI" color="neutral" variant="soft" size="xs" />
              <UBadge label="PostgreSQL + NetVips" color="neutral" variant="soft" size="xs" />
            </div>
          </div>
        </div>
      </div>

      <div class="mt-5 grid gap-3 md:grid-cols-3">
        <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('settings.about.highlights.pipelineTitle') }}</p>
          <p class="mt-1 text-xs leading-relaxed" style="color: var(--app-muted);">{{ t('settings.about.highlights.pipelineDesc') }}</p>
        </div>
        <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('settings.about.highlights.taggingTitle') }}</p>
          <p class="mt-1 text-xs leading-relaxed" style="color: var(--app-muted);">{{ t('settings.about.highlights.taggingDesc') }}</p>
        </div>
        <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('settings.about.highlights.pixivTitle') }}</p>
          <p class="mt-1 text-xs leading-relaxed" style="color: var(--app-muted);">{{ t('settings.about.highlights.pixivDesc') }}</p>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.about.shortcutsTitle')" :eyebrow="t('settings.about.shortcutsEyebrow')">
      <div class="grid gap-2 sm:grid-cols-2">
        <div
          v-for="item in shortcuts"
          :key="item.keys"
          class="flex items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs"
          style="border-color: var(--app-border); background: var(--app-surface-sub);"
        >
          <span style="color: var(--app-ink-2);">{{ item.label }}</span>
          <code class="rounded border px-2 py-0.5 font-mono text-[11px] font-semibold" style="border-color: var(--app-border-strong); background: var(--app-surface); color: var(--app-ink);">
            {{ item.keys }}
          </code>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.about.creditsTitle')" :eyebrow="t('settings.about.creditsEyebrow')">
      <div class="grid gap-2 sm:grid-cols-2">
        <div
          v-for="credit in credits"
          :key="credit.name"
          class="rounded-lg border px-3.5 py-2.5 text-xs"
          style="border-color: var(--app-border); background: var(--app-surface-sub);"
        >
          <p class="font-semibold" style="color: var(--app-ink);">{{ credit.name }}</p>
          <p class="mt-0.5" style="color: var(--app-muted);">{{ credit.desc }}</p>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { RuntimeSettingsDto } from '~/types/api'

defineProps<{
  settings?: RuntimeSettingsDto | null
}>()

const { t } = useI18n()

const shortcuts = computed(() => [
  { keys: '← / →', label: t('settings.about.shortcuts.prevNext') },
  { keys: 'F', label: t('settings.about.shortcuts.favorite') },
  { keys: 'I', label: t('settings.about.shortcuts.info') },
  { keys: '+ / - / 0', label: t('settings.about.shortcuts.zoom') },
  { keys: 'Del / Backspace', label: t('settings.about.shortcuts.trash') },
  { keys: 'Shift + Click', label: t('settings.about.shortcuts.rangeSelect') },
])

const credits = computed(() => [
  { name: 'PixAI Tagger v1.0 (ONNX)', desc: t('settings.about.credits.pixai') },
  { name: 'danbooru-zh-dict', desc: t('settings.about.credits.dict') },
  { name: 'NetVips / libvips', desc: t('settings.about.credits.netvips') },
  { name: 'Nuxt 4 & Nuxt UI', desc: t('settings.about.credits.nuxt') },
])
</script>

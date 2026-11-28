<template>
  <div class="space-y-4">
    <Panel :title="t('settings.general.appearanceTitle')" :eyebrow="t('settings.general.appearanceEyebrow')" :description="t('settings.general.appearanceDesc')">
      <template #actions>
        <UButton :label="t('settings.general.resetLocalBtn')" color="neutral" variant="outline" size="sm" @click="handleResetLocal" />
      </template>

      <div class="grid gap-4 md:grid-cols-2">
        <UFormField :label="t('settings.general.themeLabel')">
          <div class="segmented-control w-full">
            <button
              type="button"
              class="flex-1"
              :class="!isDark ? 'segmented-control-on' : ''"
              @click="isDark = false"
            >
              <UIcon name="i-heroicons-sun" class="h-4 w-4" />
              <span>{{ t('nav.lightMode') }}</span>
            </button>
            <button
              type="button"
              class="flex-1"
              :class="isDark ? 'segmented-control-on' : ''"
              @click="isDark = true"
            >
              <UIcon name="i-heroicons-moon" class="h-4 w-4" />
              <span>{{ t('nav.darkMode') }}</span>
            </button>
          </div>
        </UFormField>

        <UFormField :label="t('settings.general.languageLabel')">
          <div class="segmented-control w-full">
            <button
              v-for="item in localeItems"
              :key="item.code"
              type="button"
              class="flex-1"
              :class="locale === item.code ? 'segmented-control-on' : ''"
              @click="() => { void setLocale(item.code) }"
            >
              <span>{{ item.name }}</span>
            </button>
          </div>
        </UFormField>
      </div>
    </Panel>

    <Panel :title="t('settings.general.tagsTitle')" :eyebrow="t('settings.general.tagsEyebrow')" :description="t('settings.general.tagsDesc')">
      <div class="space-y-4">
        <div class="flex flex-wrap items-center justify-between gap-3 rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <div>
            <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('settings.general.visibleSourcesLabel') }}</p>
            <p class="text-xs" style="color: var(--app-muted);">{{ t('settings.general.visibleSourcesHint') }}</p>
          </div>
          <CommonTagSourceSwitcher />
        </div>

        <div class="grid gap-4 md:grid-cols-2">
          <UFormField :label="t('settings.general.tagFormatLabel')">
            <div class="flex flex-wrap gap-1.5">
              <button
                v-for="fmt in tagFormatOptions"
                :key="fmt.value"
                type="button"
                class="quick-pill"
                :class="{ 'quick-pill-on': prefs.tagDisplayFormat === fmt.value }"
                @click="updatePref('tagDisplayFormat', fmt.value)"
              >
                <span>{{ fmt.label }}</span>
              </button>
            </div>
            <div class="mt-2 flex items-center gap-2 text-xs" style="color: var(--app-muted);">
              <span>{{ t('settings.general.previewLabel') }}:</span>
              <span class="rounded-full border px-2.5 py-0.5 font-medium tag-chip-ai">
                {{ formatTagDisplayName(sampleTag, locale, prefs.tagDisplayFormat) }}
              </span>
            </div>
          </UFormField>

          <div class="space-y-3">
            <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <span style="color: var(--app-ink-2);">{{ t('settings.general.showAiConfidenceLabel') }}</span>
              <input
                type="checkbox"
                class="rounded"
                :checked="prefs.showAiConfidence"
                @change="updatePref('showAiConfidence', ($event.target as HTMLInputElement).checked)"
              >
            </label>

            <UFormField :label="t('settings.general.minAiConfidenceLabel', { percent: Math.round(prefs.minAiConfidence * 100) })">
              <input
                type="range"
                min="0"
                max="0.9"
                step="0.05"
                class="w-full accent-[var(--app-accent)]"
                :value="prefs.minAiConfidence"
                @input="updatePref('minAiConfidence', Number(($event.target as HTMLInputElement).value))"
              >
            </UFormField>
          </div>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.general.galleryTitle')" :eyebrow="t('settings.general.galleryEyebrow')" :description="t('settings.general.galleryDesc')">
      <div class="grid gap-4 md:grid-cols-3">
        <UFormField :label="t('settings.general.defaultViewLabel')">
          <div class="segmented-control w-full">
            <button
              type="button"
              class="flex-1"
              :class="prefs.defaultGalleryView === 'timeline' ? 'segmented-control-on' : ''"
              @click="updatePref('defaultGalleryView', 'timeline')"
            >
              {{ t('gallery.viewModes.timeline') }}
            </button>
            <button
              type="button"
              class="flex-1"
              :class="prefs.defaultGalleryView === 'mosaic' ? 'segmented-control-on' : ''"
              @click="updatePref('defaultGalleryView', 'mosaic')"
            >
              {{ t('gallery.viewModes.mosaic') }}
            </button>
          </div>
        </UFormField>

        <UFormField :label="t('settings.general.defaultDensityLabel')">
          <div class="segmented-control w-full">
            <button
              type="button"
              class="flex-1"
              :class="prefs.defaultGalleryDensity === 'comfortable' ? 'segmented-control-on' : ''"
              @click="updatePref('defaultGalleryDensity', 'comfortable')"
            >
              {{ t('gallery.densityComfortable') }}
            </button>
            <button
              type="button"
              class="flex-1"
              :class="prefs.defaultGalleryDensity === 'dense' ? 'segmented-control-on' : ''"
              @click="updatePref('defaultGalleryDensity', 'dense')"
            >
              {{ t('gallery.densityDense') }}
            </button>
          </div>
        </UFormField>

        <UFormField :label="t('settings.general.tileMaxTagsLabel')">
          <div class="flex gap-1.5">
            <button
              v-for="n in [1, 2, 3, 4, 5]"
              :key="n"
              type="button"
              class="quick-pill"
              :class="{ 'quick-pill-on': prefs.tileMaxTags === n }"
              @click="updatePref('tileMaxTags', n)"
            >
              {{ n }}
            </button>
          </div>
        </UFormField>
      </div>

      <div class="mt-4 grid gap-3 md:grid-cols-2">
        <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <span style="color: var(--app-ink-2);">{{ t('settings.general.defaultCleanModeLabel') }}</span>
          <input
            type="checkbox"
            class="rounded"
            :checked="prefs.defaultCleanMode"
            @change="updatePref('defaultCleanMode', ($event.target as HTMLInputElement).checked)"
          >
        </label>

        <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <span style="color: var(--app-ink-2);">{{ t('settings.general.hideExplicitLabel') }}</span>
          <input
            type="checkbox"
            class="rounded"
            :checked="prefs.hideExplicitByDefault"
            @change="updatePref('hideExplicitByDefault', ($event.target as HTMLInputElement).checked)"
          >
        </label>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import { useDark } from '@vueuse/core'
import { formatTagDisplayName, type TagDisplayFormat } from '~/utils/tagDisplay'

const { t, locale, locales, setLocale } = useI18n()
const toast = useToast()
const { prefs, updatePref, resetPrefs } = useUserPrefs()
const { showAllSources } = useTagDisplayPrefs()

const isDark = useDark({
  selector: 'html',
  attribute: 'class',
  valueDark: 'dark',
  valueLight: '',
})

const localeItems = computed(() =>
  locales.value
    .filter((item): item is { code: 'en' | 'ja' | 'zh-CN'; name?: string } => typeof item !== 'string')
    .map(item => ({ code: item.code, name: item.name || item.code })),
)

const tagFormatOptions = computed<Array<{ value: TagDisplayFormat; label: string }>>(() => [
  { value: 'bilingual', label: t('settings.general.tagFormats.bilingual') },
  { value: 'translated', label: t('settings.general.tagFormats.translated') },
  { value: 'original', label: t('settings.general.tagFormats.original') },
])

const sampleTag = {
  name: 'twintails',
  displayNamesJson: JSON.stringify({
    'zh-CN': '双马尾',
    ja: 'ツインテール',
    en: 'Twintails',
  }),
}

function handleResetLocal() {
  resetPrefs()
  showAllSources()
  toast.add({ title: t('settings.general.resetLocalToast'), color: 'success' })
}
</script>

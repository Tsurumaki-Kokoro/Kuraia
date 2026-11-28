<template>
  <div class="tag-source-switcher" :class="{ 'tag-source-switcher-compact': compact }" role="group" :aria-label="t('tagSources.switcherAria')">
    <button
      v-for="source in TAG_SOURCE_ORDER"
      :key="source"
      type="button"
      class="tag-source-toggle"
      :class="[
        `tag-source-toggle-${source}`,
        visibleSources[source] ? 'is-on' : 'is-off',
        compact ? 'is-compact' : '',
      ]"
      :aria-pressed="visibleSources[source]"
      :title="t('tagSources.toggleAria', { source: t(`tagSources.${source}Full`) })"
      @click="toggleSource(source)"
    >
      <UIcon :name="TAG_SOURCE_META[source].icon" class="h-3.5 w-3.5 shrink-0" />
      <span :class="hideLabelOnMobile ? 'hidden sm:inline' : ''">{{ t(`tagSources.${source}`) }}</span>
      <span v-if="counts && counts[source] !== undefined" class="tag-source-count">{{ counts[source] }}</span>
    </button>
  </div>
</template>

<script setup lang="ts">
import { TAG_SOURCE_META, TAG_SOURCE_ORDER, type TagSourceKey } from '~/composables/useTagDisplayPrefs'

defineProps<{
  compact?: boolean
  counts?: Partial<Record<TagSourceKey, number>>
  hideLabelOnMobile?: boolean
}>()

const { t } = useI18n()
const { visibleSources, toggleSource } = useTagDisplayPrefs()
</script>

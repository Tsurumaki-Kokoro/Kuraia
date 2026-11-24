<template>
  <UApp :locale="uiLocale">
    <NuxtLayout>
      <NuxtPage />
    </NuxtLayout>
  </UApp>
</template>

<script setup lang="ts">
import { en, ja, zh_cn } from '@nuxt/ui/locale'

const { locale } = useI18n()

const uiLocale = computed(() => {
  if (locale.value === 'ja') return ja
  if (locale.value === 'zh-CN') return zh_cn
  return en
})

useHead({
  htmlAttrs: {
    lang: () => locale.value,
  },
})
</script>

export const useAppStore = defineStore('app', () => {
  const viewMode = ref<'grid' | 'compact' | 'table'>('grid')

  return { viewMode }
})

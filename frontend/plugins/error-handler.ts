export default defineNuxtPlugin(() => {
  const toast = useToast()

  // Global Vue error handler
  const app = useNuxtApp()

  app.vueApp.config.errorHandler = (err, _instance, _info) => {
    console.error('Global error:', err)
    toast.add({
      title: 'Unexpected Error',
      description: err instanceof Error ? err.message : 'Something went wrong',
      color: 'error',
    })
  }

  // Unhandled promise rejections (non-Axios/ofetch errors)
  window.addEventListener('unhandledrejection', (event) => {
    console.error('Unhandled rejection:', event.reason)
  })
})

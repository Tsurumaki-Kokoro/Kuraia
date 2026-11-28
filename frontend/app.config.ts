export default defineAppConfig({
  ui: {
    colors: {
      primary: 'emerald',
      neutral: 'stone',
    },
    button: {
      slots: {
        base: 'font-medium',
      },
      defaultVariants: {
        size: 'sm',
      },
    },
    input: {
      defaultVariants: {
        size: 'sm',
      },
    },
    select: {
      defaultVariants: {
        size: 'sm',
      },
    },
    selectMenu: {
      defaultVariants: {
        size: 'sm',
      },
    },
    modal: {
      slots: {
        content: 'rounded-lg',
      },
    },
  },
})

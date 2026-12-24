const date = new Intl.DateTimeFormat('en', { dateStyle: 'medium' })
export const formatDate = (iso: string) => date.format(new Date(iso))

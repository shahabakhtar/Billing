import { beforeEach, describe, expect, it, vi } from 'vitest'
import { listAdminUsers } from './adminUsers'

const post = vi.fn()
vi.mock('@/api/http', () => ({ api: { post: (...args: unknown[]) => post(...args) } }))

describe('listAdminUsers', () => {
  beforeEach(() => post.mockReset())

  it('posts the page request with names sorted by first name', async () => {
    post.mockResolvedValue({ items: [], totalItems: 0, totalPages: 0, pageNumber: 1, pageSize: 10 })

    await listAdminUsers({ search: 'raza', filters: { status: 'Locked' }, sort: 'name', dir: 'asc', page: 1, size: 10 })

    expect(post).toHaveBeenCalledWith('/api/admin/users/list', {
      pageNumber: 1,
      pageSize: 10,
      searchTerm: 'raza',
      filters: { status: 'Locked' },
      sortBy: 'firstName',
      sortMode: 'asc',
    })
  })
})

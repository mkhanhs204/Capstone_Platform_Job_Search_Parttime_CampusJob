import test from 'node:test'
import assert from 'node:assert/strict'
import { formatCommunityTime, mergeCommunityPosts } from '../src/pages/communityPresentation.ts'

test('UTC timestamps display in Vietnam time', () => {
  assert.equal(formatCommunityTime('2026-10-31T08:09:29Z'), '15:09 31/10/2026')
})
test('legacy timezone-less UTC timestamps have the same display', () => {
  assert.equal(formatCommunityTime('2026-10-31T08:09:29'), formatCommunityTime('2026-10-31T08:09:29Z'))
})
test('an explicit offset is not added twice', () => {
  assert.equal(formatCommunityTime('2026-10-31T15:09:29+07:00'), formatCommunityTime('2026-10-31T08:09:29Z'))
})
test('invalid dates do not crash the feed', () => {
  assert.equal(formatCommunityTime('invalid'), '—')
})

test('a guest feed never includes restricted posts', () => {
  assert.deepEqual(mergeCommunityPosts([{ id: 1, isHidden: true, authorId: 'author' }], [{ id: 2, isHidden: true, authorId: 'author' }]), [])
})

test('authors can see their own pending posts without seeing another author private content', () => {
  const pending = { id: 1, isHidden: true, authorId: 'author' }
  assert.deepEqual(mergeCommunityPosts([], [pending, { id: 2, isHidden: true, authorId: 'other' }], 'author'), [pending])
})

test('author verdict replaces a stale public copy and does not duplicate the post', () => {
  const previous = { id: 1, isHidden: false, authorId: 'author' }
  const updated = { ...previous, isHidden: true }
  assert.deepEqual(mergeCommunityPosts([previous], [updated], 'author'), [updated])
})

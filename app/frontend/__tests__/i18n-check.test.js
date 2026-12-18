/* global require, test, expect */
/* eslint-disable @typescript-eslint/no-require-imports */
const { check } = require('../../scripts/i18n-check');

test('all frontend translation keys exist in Turkish and English', () => {
    expect(check()).toEqual([]);
});

import { resolveApiUrl } from './api-url';

describe('resolveApiUrl', () => {
  it('uses the host alias on the Android emulator', () => {
    expect(resolveApiUrl('android')).toBe('http://10.0.2.2:5080');
  });

  it('uses localhost in the browser', () => {
    expect(resolveApiUrl('web')).toBe('http://localhost:5080');
  });
});

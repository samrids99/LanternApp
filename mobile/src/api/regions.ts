import type { Region } from './types';

export async function getRegions(): Promise<Region[]> {
  const baseUrl = process.env.EXPO_PUBLIC_API_URL;
  if (!baseUrl) {
    throw new Error('EXPO_PUBLIC_API_URL is not set');
  }

  const url = `${baseUrl}/regions`;
  const response = await fetch(url);

  if (!response.ok) {
    throw new Error(`GET ${url} failed with status ${response.status}`);
  }

  return (await response.json()) as Region[];
}

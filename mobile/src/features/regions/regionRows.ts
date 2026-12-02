import type { Region } from '../../api/types';

export type RegionRow = {
  region: Region;
  depth: number;
};

export function buildRegionRows(regions: Region[]): RegionRow[] {
  const ids = new Set(regions.map((r) => r.id));
  const childrenByParent = new Map<number | null, Region[]>();

  for (const region of regions) {
    // A region whose parent isn't in the list is shown at the top level.
    const parentId =
      region.parentRegionId !== null && ids.has(region.parentRegionId)
        ? region.parentRegionId
        : null;

    const siblings = childrenByParent.get(parentId) ?? [];
    siblings.push(region);
    childrenByParent.set(parentId, siblings);
  }

  const rows: RegionRow[] = [];

  function visit(parentId: number | null, depth: number) {
    const children = childrenByParent.get(parentId) ?? [];
    children.sort((a, b) => a.name.localeCompare(b.name));

    for (const child of children) {
      rows.push({ region: child, depth });
      visit(child.id, depth + 1);
    }
  }

  visit(null, 0);

  if (rows.length !== regions.length) {
    throw new Error('Region data contains a parent loop.');
  }

  return rows;
}

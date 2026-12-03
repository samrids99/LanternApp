import type { Region } from '../../api/types';
import { buildRegionRows } from './regionRows';

function region(
  id: number,
  name: string,
  parentRegionId: number | null,
): Region {
  return {
    id,
    name,
    type: 'Area',
    parentRegionId,
    centroidLat: 0,
    centroidLng: 0,
  };
}

describe('buildRegionRows', () => {
  it('puts each region directly under its parent, with its depth', () => {
    const regions = [
      region(5, 'Hawes', 4),
      region(2, 'Peak District', 1),
      region(4, 'Yorkshire Dales', 1),
      region(1, 'England', null),
      region(3, 'Bakewell', 2),
    ];

    const rows = buildRegionRows(regions);

    expect(rows.map((row) => [row.region.name, row.depth])).toEqual([
      ['England', 0],
      ['Peak District', 1],
      ['Bakewell', 2],
      ['Yorkshire Dales', 1],
      ['Hawes', 2],
    ]);
  });

  it('does not crash when given an empty list', () => {
    const regions: Region[] = [];

    const rows = buildRegionRows(regions);

    expect(rows).toEqual([]);
  });

  it('shows a region at the top level when its parent does not exist', () => {
    const regions = [region(1, 'Bakewell', 99)];

    const rows = buildRegionRows(regions);

    expect(rows.map((row) => [row.region.name, row.depth])).toEqual([
      ['Bakewell', 0],
    ]);
  });

  it('throws an error when there is a parent loop', () => {
    const regions = [region(1, 'Bakewell', 2), region(2, 'Peak District', 1)];

    expect(() => buildRegionRows(regions)).toThrow('parent loop');
  });

  it('sorts siblings by name, whatever order they arrive in', () => {
    const regions = [
      region(1, 'England', null),
      region(2, 'Peak District', 1),
      region(3, 'Chrome Hill', 2),
      region(4, 'Bakewell', 2),
    ];

    const rows = buildRegionRows(regions);

    expect(rows.map((row) => [row.region.name, row.depth])).toEqual([
      ['England', 0],
      ['Peak District', 1],
      ['Bakewell', 2],
      ['Chrome Hill', 2],
    ]);
  });
});

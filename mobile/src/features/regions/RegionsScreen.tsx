import { useEffect, useState } from 'react';
import {
  ActivityIndicator,
  FlatList,
  StyleSheet,
  Text,
  View,
} from 'react-native';
import { getRegions } from '../../api/regions';
import { buildRegionRows } from './regionRows';
import type { RegionRow } from './regionRows';

export default function RegionsScreen() {
  const [rows, setRows] = useState<RegionRow[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;

    async function load() {
      try {
        const data = await getRegions();
        if (!cancelled) setRows(buildRegionRows(data));
      } catch (e) {
        if (!cancelled) {
          setError(e instanceof Error ? e.message : 'Something went wrong');
        }
      } finally {
        if (!cancelled) setLoading(false);
      }
    }

    load();

    return () => {
      cancelled = true;
    };
  }, []);

  if (loading) {
    return (
      <View style={styles.centre}>
        <ActivityIndicator />
      </View>
    );
  }

  if (error) {
    return (
      <View style={styles.centre}>
        <Text style={styles.name}>Could not load regions</Text>
        <Text style={styles.type}>{error}</Text>
      </View>
    );
  }

  return (
    <FlatList
      data={rows}
      keyExtractor={(row) => String(row.region.id)}
      renderItem={({ item }) => (
        <View style={[styles.row, { paddingLeft: 16 + item.depth * 24 }]}>
          <Text style={styles.name}>{item.region.name}</Text>
          <Text style={styles.type}>{item.region.type}</Text>
        </View>
      )}
    />
  );
}

const styles = StyleSheet.create({
  centre: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: 16,
  },
  row: { padding: 16, borderBottomWidth: StyleSheet.hairlineWidth },
  name: { fontSize: 18 },
  type: { fontSize: 14, opacity: 0.6 },
});

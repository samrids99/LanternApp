import { StyleSheet, Text, View } from 'react-native';

function RegionsScreen() {
  return (
    <View style={styles.container}>
      <Text>Regions</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, alignItems: 'center', justifyContent: 'center' },
});

export default RegionsScreen;

import { createNativeStackNavigator } from '@react-navigation/native-stack';
import RegionsScreen from '../features/regions/RegionsScreen';

// Every screen and the params it takes. `undefined` means no params.
export type RootStackParamList = {
  Regions: undefined;
};

const Stack = createNativeStackNavigator<RootStackParamList>();

function RootNavigator() {
  return (
    <Stack.Navigator initialRouteName="Regions">
      <Stack.Screen name="Regions" component={RegionsScreen} />
    </Stack.Navigator>
  );
}

export default RootNavigator;

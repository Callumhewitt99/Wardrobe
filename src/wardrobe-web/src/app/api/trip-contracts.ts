import { precipitationChoices, StyledGarment, StylistSource } from './stylist-contracts';
import { Formality } from './wardrobe-contracts';

export interface TripPreferences {
  allowClothingReuse: boolean;
  maxDistinctClothingItems: number | null;
  hasLaundryAccess: boolean;
}
export interface TripWeather {
  lowC: number | null;
  highC: number | null;
  precipitation: (typeof precipitationChoices)[number];
}
export interface TripDayInput {
  date: string;
  activityNotes: string | null;
  dressCode: Formality | null;
  weather: TripWeather | null;
  eveningActivityNotes: string | null;
  eveningDressCode: Formality | null;
}
export interface TripBasics {
  title: string;
  destination: string;
  startDate: string;
  endDate: string;
  timeZoneId: string | null;
  preferences?: TripPreferences;
}
export type EditTripRequest = Partial<TripBasics> & {
  expectedVersion: number;
  days?: TripDayInput[];
  confirmRemovePlannedDays?: boolean;
};
export interface TripSummary extends Omit<TripBasics, 'preferences'> {
  id: string;
  version: number;
}
export interface TripDayOutfit {
  id: string;
  label: string;
  explanation: string;
  sortOrder: number;
  items: StyledGarment[];
}
export interface TripDayDetail extends TripDayInput {
  id: string;
  outfits: TripDayOutfit[];
}
export interface PackingDetail {
  id: string;
  source: 'Generated' | 'Manual';
  clothingItemId: string | null;
  label: string;
  quantity: number;
  isPacked: boolean;
  useDates: string[];
  isUnavailable: boolean;
  imageUrl: string | null;
}
export interface TripPlanInfo {
  generatedUtc: string;
  providerSource: StylistSource | null;
  providerOutfits: number;
  localOutfits: number;
  needsRegeneration: boolean;
  warnings: string[];
}
export interface TripDetail extends TripSummary {
  preferences: TripPreferences;
  days: TripDayDetail[];
  packing: PackingDetail[];
  plan: TripPlanInfo | null;
  warnings: string[];
  createdUtc: string;
  updatedUtc: string;
}
export interface PackingFields {
  label: string;
  quantity: number;
}
export interface PackingEdit {
  id: string;
  fields: Partial<PackingFields> & { isPacked?: boolean };
}

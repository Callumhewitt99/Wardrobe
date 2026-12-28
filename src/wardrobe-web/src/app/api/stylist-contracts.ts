import { Availability, Category, Colour, Formality, ReviewState } from './wardrobe-contracts';

export const outfitSlots = [
  'BaseTop',
  'Bottom',
  'OnePiece',
  'MidLayer',
  'Outerwear',
  'Footwear',
  'Accessory',
] as const;
export type OutfitSlot = (typeof outfitSlots)[number];
export const slotCategory: Record<OutfitSlot, Category> = {
  BaseTop: 'Top',
  Bottom: 'Bottom',
  OnePiece: 'OnePiece',
  MidLayer: 'Top',
  Outerwear: 'Outerwear',
  Footwear: 'Footwear',
  Accessory: 'Accessory',
};
export const precipitationChoices = ['Unknown', 'None', 'Rain', 'Snow', 'Mixed'] as const;
export type StylistSource = 'RuleBased' | 'Fake' | 'AI';
export type SavedSource = 'Manual' | 'AI';

export interface ManualWeather {
  temperatureC: number | null;
  precipitation: (typeof precipitationChoices)[number];
  source: 'Manual';
}
export interface OutfitSelection {
  clothingItemId: string;
  slot: OutfitSlot;
  isLocked?: boolean;
}
export interface StyledGarment extends OutfitSelection {
  isLocked: boolean;
  name: string;
  category: Category;
  primaryColour: Colour;
  availability: Availability;
  reviewState: ReviewState;
  isArchived: boolean;
  imageUrl: string | null;
}
export interface GenerateOutfitsRequest {
  occasion: string;
  dressCode: Formality | null;
  weather: ManualWeather | null;
  lockedItems: OutfitSelection[];
  excludedItemIds: string[];
  count: number;
}
export interface OutfitSuggestion {
  title: string;
  explanation: string;
  items: StyledGarment[];
}
export interface OutfitGeneration {
  source: StylistSource;
  suggestions: OutfitSuggestion[];
  warnings: string[];
}
export interface SaveOutfitRequest {
  name: string;
  occasion: string;
  items: OutfitSelection[];
  dressCode: Formality | null;
  weather: ManualWeather | null;
  explanation: string;
  notes: string | null;
  source: SavedSource;
}
export interface OutfitDetail extends Omit<SaveOutfitRequest, 'items'> {
  id: string;
  version: number;
  createdUtc: string;
  updatedUtc: string;
  items: StyledGarment[];
  warnings: string[];
}
export interface EditOutfitRequest {
  expectedVersion: number;
  name: string;
  notes: string | null;
}
export interface WearEvent {
  id: string;
  wornDate: string;
  outfitId: string | null;
  itemIds: string[];
  notes: string | null;
  createdUtc: string;
}
export const sourceLabel: Record<StylistSource, string> = {
  RuleBased: 'Rule-based',
  Fake: 'Development fake',
  AI: 'AI-assisted',
};

export function calendarToday(timeZone: string): string {
  const now = new Date();
  try {
    const parts = new Intl.DateTimeFormat('en-GB', {
      timeZone,
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).formatToParts(now);
    return ['year', 'month', 'day']
      .map((type) => parts.find((part) => part.type === type)?.value)
      .join('-');
  } catch {
    return now.toISOString().slice(0, 10);
  }
}

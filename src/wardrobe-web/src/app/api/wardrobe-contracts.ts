export const categories = [
  'Top',
  'Bottom',
  'Outerwear',
  'Footwear',
  'Accessory',
  'OnePiece',
  'Other',
] as const;
export const colours = [
  'Black',
  'White',
  'Grey',
  'Navy',
  'Blue',
  'Green',
  'Brown',
  'Beige',
  'Cream',
  'Red',
  'Orange',
  'Yellow',
  'Purple',
  'Pink',
  'Multicolour',
  'Other',
  'Unknown',
] as const;
export const formalities = [
  'Casual',
  'SmartCasual',
  'Business',
  'Formal',
  'Sportswear',
  'Unknown',
] as const;
export const seasons = ['Spring', 'Summer', 'Autumn', 'Winter', 'AllSeason', 'Unknown'] as const;
export const warmths = ['Light', 'Medium', 'Heavy', 'Unknown'] as const;
export const availabilities = ['Available', 'Laundry', 'Unavailable'] as const;
export const reviewStates = ['Draft', 'NeedsReview', 'Ready'] as const;
export type Category = (typeof categories)[number];
export type Colour = (typeof colours)[number];
export type Formality = (typeof formalities)[number];
export type Season = (typeof seasons)[number];
export type Warmth = (typeof warmths)[number];
export type Availability = (typeof availabilities)[number];
export type ReviewState = (typeof reviewStates)[number];
export type ImageKind = 'Original' | 'Thumbnail' | 'Processed';
export type JobOperation = 'Thumbnail' | 'BackgroundRemoval' | 'Tagging';
export type JobStatus = 'Pending' | 'Running' | 'Succeeded' | 'Failed' | 'Cancelled';

export interface OwnerSummary {
  id: string;
  displayName: string;
  timeZoneId: string;
  currencyCode: string;
}
export interface PagedResponse<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}
export interface ClothingSummary {
  id: string;
  name: string;
  category: Category;
  primaryColour: Colour;
  formality: Formality;
  availability: Availability;
  reviewState: ReviewState;
  thumbnailUrl: string | null;
  version: number;
  isFavourite: boolean;
}
export interface ImageSummary {
  id: string;
  kind: ImageKind;
  url: string;
  mimeType: string;
  width: number;
  height: number;
  byteCount: number;
}
export interface JobSummary {
  id: string;
  operation: JobOperation;
  status: JobStatus;
  attemptCount: number;
  maxAttempts: number;
  nextAttemptUtc: string;
  errorCode: string | null;
  safeErrorMessage: string | null;
  completedUtc: string | null;
}
export interface EditableFields {
  name: string;
  category: Category;
  subcategory: string | null;
  brand: string | null;
  sizeLabel: string | null;
  material: string | null;
  primaryColour: Colour;
  secondaryColour: Colour | null;
  formality: Formality;
  seasons: Season[];
  warmth: Warmth;
  availability: Availability;
  notes: string | null;
  purchasePriceMinor: number | null;
  currencyCode: string | null;
}
export const suggestionFieldNames = [
  'name',
  'category',
  'subcategory',
  'brand',
  'sizeLabel',
  'primaryColour',
  'secondaryColour',
  'material',
  'formality',
  'seasons',
  'warmth',
  'notes',
] as const;
export type SuggestionFieldName = (typeof suggestionFieldNames)[number];
export interface SuggestionFields extends Omit<
  EditableFields,
  'availability' | 'purchasePriceMinor' | 'currencyCode'
> {
  schemaVersion: number;
  uncertainFields: SuggestionFieldName[];
}
export interface ClothingSuggestion {
  id: string;
  source: string;
  providerName: string | null;
  modelId: string | null;
  schemaVersion: number;
  fields: SuggestionFields;
  reviewStatus: 'Pending' | 'Approved' | 'Discarded';
  baseItemVersion: number;
  isStale: boolean;
  isFake: boolean;
  createdUtc: string;
  reviewedUtc: string | null;
}
export interface ClothingDetail extends EditableFields {
  id: string;
  isFavourite: boolean;
  reviewState: ReviewState;
  createdUtc: string;
  updatedUtc: string;
  archivedUtc: string | null;
  version: number;
  images: ImageSummary[];
  jobs: JobSummary[];
  suggestions: ClothingSuggestion[];
}
export type ClothingPatch = { expectedVersion: number } & Partial<EditableFields>;
export interface ClothingQuery {
  search?: string;
  category?: Category;
  colour?: Colour;
  formality?: Formality;
  season?: Season;
  availability?: Availability;
  reviewState?: ReviewState;
  includeArchived?: boolean;
  favouritesOnly?: boolean;
  page?: number;
  pageSize?: number;
}
export interface BackgroundRemovalStatus {
  isAvailable: boolean;
  unavailableCode: string | null;
  detail: string;
}
export interface VisionStatus {
  mode: string;
  provider: string;
  modelId: string | null;
  isAvailable: boolean;
  sendsPhotos: boolean;
  unavailableCode: string | null;
  safeMessage: string | null;
}
export function label(value: string): string {
  const words = value.replace(/([a-z])([A-Z])/g, '$1 $2');
  return words.charAt(0).toUpperCase() + words.slice(1);
}
export function activeJobs(jobs: JobSummary[]): boolean {
  return jobs.some((job) => job.status === 'Pending' || job.status === 'Running');
}
export function privateImageUrl(value: string | null): string | null {
  return value &&
    /^\/api\/v1\/images\/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value)
    ? value
    : null;
}

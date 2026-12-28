import { HttpErrorResponse } from '@angular/common/http';

export interface UiProblem {
  message: string;
  status: number;
  code: string | null;
  currentVersion: number | null;
  retryAfterSeconds: number | null;
}
export function problemCode(error: unknown): string | null {
  if (!(error instanceof HttpErrorResponse) || !error.error || typeof error.error !== 'object')
    return null;
  const value: unknown = (error.error as Record<string, unknown>)['code'];
  return typeof value === 'string' && /^[a-z0-9_]{1,100}$/.test(value) ? value : null;
}
export function apiProblem(
  error: unknown,
  fallback = 'This request could not be completed. Try again.',
): UiProblem {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  const code = problemCode(error);
  const messages: Record<string, string> = {
    invalid_login: 'Unable to sign in with those credentials.',
    csrf_invalid: 'Your security token could not be refreshed. Try the action again.',
    https_required: 'Open Threadkeep through its trusted HTTPS address before signing in.',
    owner_setup_required: 'The local owner needs to be set up on the host first.',
    stale_version:
      'This item changed since you opened the form. Your edits are still here. Reload the saved values before trying again.',
    suggestion_stale:
      'Newer changes exist. Keep those changes, or copy selected suggestion values into a manual edit.',
    suggestion_already_reviewed: 'This suggestion was already reviewed. Refresh the saved item.',
    idempotency_conflict:
      'This upload key belongs to different content. Check the wardrobe before choosing the file again.',
    upload_in_progress:
      'The server is still handling this upload. Wait a moment, then retry with the same key.',
    unsupported_image:
      'Choose a JPEG, PNG, or WebP. Convert HEIC/HEIF to JPEG or use a compatible camera format.',
    unsupported_image_depth: 'Choose an 8-bit PNG, JPEG, or WebP.',
    animated_image_unsupported: 'Choose a still image rather than an animation.',
    invalid_image: 'The image could not be decoded. Choose another supported photo.',
    image_dimensions_exceeded:
      'The image exceeds the server’s decoded size limit. Resize it before uploading.',
    upload_too_large: 'The file exceeds the server’s upload size limit.',
    validation_failed: 'Check the supplied fields, lengths, and controlled values before saving.',
    invalid_owner_preferences:
      'Enter a display name, valid time zone and three-letter currency code.',
    invalid_time_zone: 'Use a time zone ID supported by the host, such as Europe/London.',
    invalid_laundry_selection: 'Choose distinct garments from the current page.',
    invalid_laundry_state:
      'One or more garments changed. Reload and select eligible garments again.',
    invalid_weather_location: 'Use a destination or city name of 2–160 characters.',
    job_not_retryable: 'This job is already pending, running, or complete. Refresh its status.',
    job_already_queued: 'This operation is already queued. Refresh its status.',
    vision_disabled: 'Recognition is disabled. You can enter and approve details manually.',
    vision_consent_required: 'Cloud photo processing is off. Manual review remains available.',
    vision_configuration_required:
      'Recognition is not configured. Manual review remains available.',
    background_removal_unavailable: 'Background removal is off. The original remains available.',
    fake_background_removal_unavailable:
      'Development mode simulates unavailable background removal.',
    background_removal_configuration_required:
      'The host needs the local background remover and its pinned model. The original remains available.',
    background_mask_inconclusive:
      'No clear foreground could be separated. Keep the original or try another photo.',
    outfit_infeasible:
      'A complete outfit needs footwear and either a one-piece or both a top and bottom. Check ready, available garments or adjust your locks and exclusions.',
    invalid_locked_items:
      'A locked piece is unavailable or does not fit its slot. Check the wardrobe or unlock the piece and regenerate.',
    outfit_items_unavailable:
      'One or more pieces are no longer ready and available. Check the wardrobe and regenerate before saving.',
    invalid_outfit:
      'This combination does not cover the required slots. Generate a fresh option before saving.',
    outfit_inventory_changed:
      'Availability changed during generation. Check your locks and try again.',
    invalid_trip_dates: 'Choose a valid range of one to 14 calendar days, including both dates.',
    trip_date_confirmation_required:
      'These dates have saved outfits. Confirm the removal before saving.',
    trip_outfit_infeasible:
      'Ready clothing cannot cover every outfit on these dates. Check footwear and either a one-piece or both a top and bottom.',
    trip_reuse_disabled_infeasible:
      'There are too few ready pieces for this itinerary without reuse. Allow garments to repeat or add available pieces.',
    invalid_trip_plan:
      'The proposed outfits could not cover every date. The saved plan is still available.',
    trip_inventory_changed:
      'Garment availability changed during planning. Review the wardrobe and regenerate.',
    trip_days_changed:
      'The trip dates changed during planning. Reload the trip before trying again.',
    trip_days_incomplete:
      'The saved itinerary is missing dates from the trip range. Review the trip details before planning.',
    trip_planning_timeout:
      'Planning took too long. Your saved outfits and checklist are still available.',
    generated_packing_fields: 'Only the packed flag can change on a piece from the itinerary.',
    generated_packing_removal:
      'Regenerate the outfits to change which wardrobe pieces are included.',
  };
  let message = code && Object.hasOwn(messages, code) ? messages[code] : undefined;
  if (!message) {
    if (status === 0)
      message =
        'The server could not be reached. Check the connection and trusted certificate, then try again.';
    else if (status === 401) message = 'Your session has ended. Sign in again to continue.';
    else if (status === 403)
      message = 'This action was not authorized. Refresh the page or sign in again.';
    else if (status === 404) message = 'This item is unavailable or you do not have access to it.';
    else if (status === 413) message = 'This request is too large. Choose a smaller file.';
    else if (status === 429) message = 'Too many requests. Wait before trying again.';
    else if (status === 503)
      message = 'This feature is temporarily unavailable. Try again or continue manually.';
    else message = fallback;
  }
  const raw: unknown =
    error instanceof HttpErrorResponse && error.error && typeof error.error === 'object'
      ? (error.error as Record<string, unknown>)['currentVersion']
      : null;
  const retry = error instanceof HttpErrorResponse ? Number(error.headers.get('Retry-After')) : NaN;
  return {
    message,
    status,
    code,
    currentVersion: typeof raw === 'number' && Number.isSafeInteger(raw) && raw > 0 ? raw : null,
    retryAfterSeconds: Number.isFinite(retry) && retry > 0 ? Math.min(retry, 86400) : null,
  };
}

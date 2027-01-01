/** A notification raised by the page itself (not by a push message). */
export interface InAppAlertInput {
  title: string
  body: string
  /** Where the "Open" button goes; defaults to the current page. */
  url?: string
  /** Order token, used to stop the server's repeats when dismissed. */
  token?: string | null
  /** Workspace logo shown on the ringing alert; null uses the FastBip bell. */
  icon?: string | null
  /** Push tag; a manual reminder uses a new tag for each tap. */
  tag?: string
}

export const IN_APP_ALERT_EVENT = 'fastbip:alert'

/**
 * Shows the same animated, vibrating banner a push uses. For events the page
 * only learns about when it is opened (for example an order that is already
 * ready when the customer taps the QR link), no push ever arrives.
 */
export function showInAppAlert(alert: InAppAlertInput): void {
  window.dispatchEvent(
    new CustomEvent<InAppAlertInput>(IN_APP_ALERT_EVENT, { detail: alert }),
  )
}

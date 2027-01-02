import { useCallback, useState } from 'react'
import type { FormEvent } from 'react'
import { getErrorMessages } from '../../services/apiClient'
import { orderService } from '../../services/orderService'
import { useAsyncResource } from '../../hooks/useAsyncResource'
import { useI18n } from '../../i18n/i18nContext'
import type { OrderNumberAvailability, OrderResponse } from '../../types/order'
import type { StoreResponse } from '../../types/store'
import { Alert } from '../ui/Alert'
import { OrderNumberPad } from './OrderNumberPad'

const EMPTY_AVAILABILITY: OrderNumberAvailability = { ranges: [], available: [] }

interface CreateOrderFormProps {
  stores: StoreResponse[]
  storeId: string
  onStoreChange: (storeId: string) => void
  onCreated: (order: OrderResponse) => void
  /** Bump after a status change so numbers freed by completed/cancelled orders reappear. */
  refreshKey?: number
}

export function CreateOrderForm({
  stores,
  storeId,
  onStoreChange,
  onCreated,
  refreshKey = 0,
}: CreateOrderFormProps) {
  const { t } = useI18n()
  const loadNumbers = useCallback(
    () =>
      storeId
        ? orderService.availableNumbers(storeId)
        : Promise.resolve(EMPTY_AVAILABILITY),
    [storeId],
  )

  const numbersResource = useAsyncResource(loadNumbers, `${storeId}:${refreshKey}`)
  const availability = numbersResource.data ?? EMPTY_AVAILABILITY
  const numbers = availability.available
  const ranges = availability.ranges

  const [chosenNumber, setChosenNumber] = useState('')
  const [busy, setBusy] = useState(false)
  const [errors, setErrors] = useState<string[] | null>(null)

  // Keep the selection valid as numbers are taken by other orders: when the
  // chosen number is gone, fall back to the first free one.
  const orderNumber = numbers.some((number) => String(number) === chosenNumber)
    ? chosenNumber
    : numbers.length > 0
      ? String(numbers[0])
      : ''

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const validation: string[] = []
    if (!storeId) validation.push(t('Select a store.'))
    if (!orderNumber) validation.push(t('Select an order number.'))

    if (validation.length > 0) {
      setErrors(validation)
      return
    }

    setBusy(true)
    setErrors(null)
    try {
      const order = await orderService.create({ storeId, orderNumber })
      onCreated(order)
      numbersResource.reload()
    } catch (error) {
      setErrors(getErrorMessages(error))
      numbersResource.reload()
    } finally {
      setBusy(false)
    }
  }

  const noNumbersLeft = !numbersResource.loading && numbers.length === 0

  return (
    <form className="flex flex-col gap-4" onSubmit={handleSubmit} noValidate>
      <Alert messages={errors} />
      <Alert messages={numbersResource.error ? [numbersResource.error] : null} />

      <div className="flex flex-col gap-1 sm:max-w-xs">
        <label className="text-sm font-medium" htmlFor="order-store">
          {t('Store')} <span className="text-error">*</span>
        </label>
        <select
          id="order-store"
          className="select w-full"
          value={storeId}
          disabled={busy || stores.length === 0}
          onChange={(event) => onStoreChange(event.target.value)}
        >
          {stores.length === 0 && <option value="">{t('No stores available')}</option>}
          {stores.map((store) => (
            <option key={store.id} value={store.id}>
              {store.name}
            </option>
          ))}
        </select>
      </div>

      <div className="rounded-box border border-base-300 bg-base-200 p-3 sm:p-4">
        <div className="mb-3 flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-baseline gap-3">
            <span className="text-xs font-medium uppercase tracking-wide text-base-content/60">
              {t('Order number')}
            </span>
            <span className="font-mono text-4xl font-semibold tabular-nums text-primary sm:text-3xl">
              {orderNumber ? orderNumber : '—'}
            </span>
          </div>
          <button
            type="submit"
            className="btn btn-primary min-h-12 w-full text-base sm:w-auto sm:min-h-0 sm:text-sm"
            disabled={busy || !storeId || numbers.length === 0}
          >
            {busy ? <span className="loading loading-spinner loading-sm" /> : t('Create order')}
          </button>
        </div>

        <OrderNumberPad
          ranges={ranges}
          available={numbers}
          value={orderNumber}
          onChange={setChosenNumber}
          disabled={busy}
          loading={numbersResource.loading}
        />
      </div>

      {noNumbersLeft && !numbersResource.error && (
        <Alert variant="info">
          {t(
            'All numbers in your range are in use. Complete, cancel or wait for an order to age out to free one.',
          )}
        </Alert>
      )}
    </form>
  )
}

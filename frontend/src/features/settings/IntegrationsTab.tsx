import { useQuery } from '@tanstack/react-query'
import { settingsApi } from '../../api/endpoints'
import { errorMessage } from '../../api/http'
import { Badge, Card, ErrorState, Loading } from '../../components/ui'
import { EffiSettingsCard } from '../effi/EffiSettingsCard'

export function IntegrationsTab() {
  const status = useQuery({ queryKey: ['integrations'], queryFn: settingsApi.integrations })
  if (status.isLoading) return <Loading />
  if (status.isError || !status.data) return <ErrorState error={errorMessage(status.error)} onRetry={() => void status.refetch()} />
  const s = status.data
  return (
    <div className="space-y-4">
      <EffiSettingsCard />
      <Card title="Servicios del servidor">
        <p className="mb-3 text-sm text-slate-600">Se configuran en el servidor (variables de entorno). Acá ves si están activos.</p>
        <ul className="grid gap-2 text-sm sm:grid-cols-2">
          <li className="flex items-center justify-between rounded-lg border border-slate-200 px-3 py-2">
            <span>Almacenamiento de fotos</span>
            <Badge tone="blue">{s.storageProvider === 'S3' ? 'S3 / R2' : 'Disco local'}</Badge>
          </li>
          {Object.entries(s.notificationChannels).map(([channel, on]) => (
            <li key={channel} className="flex items-center justify-between rounded-lg border border-slate-200 px-3 py-2">
              <span>Envío por {channel === 'Sms' ? 'SMS' : channel}</span>
              <Badge tone={on ? 'green' : 'slate'}>{on ? 'Activo' : 'No configurado'}</Badge>
            </li>
          ))}
          <li className="flex items-center justify-between rounded-lg border border-slate-200 px-3 py-2">
            <span>Sugerencias con IA (Claude)</span>
            <Badge tone={s.aiConfigured ? 'green' : 'slate'}>{s.aiConfigured ? 'Activo' : 'No configurado'}</Badge>
          </li>
        </ul>
      </Card>
    </div>
  )
}

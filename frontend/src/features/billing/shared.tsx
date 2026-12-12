import { useMutation } from '@tanstack/react-query'
import { toast } from 'sonner'
import { authApi } from '../../api/endpoints'
import { errorMessage } from '../../api/http'
import { Alert } from '../../components/ui'

export const SUBSCRIPTION_KEY = ['billing', 'subscription'] as const

export function VerifyEmailAlert() {
  const resend = useMutation({
    mutationFn: authApi.resendVerification,
    onSuccess: () => toast.success('Le enviamos un nuevo link. Revise también la carpeta de spam.'),
    onError: (err) => toast.error(errorMessage(err)),
  })
  return (
    <Alert tone="amber">
      Confirme su email con el link que le enviamos para recibir avisos de pagos y recuperar su contraseña.{' '}
      <button type="button" className="font-medium underline" disabled={resend.isPending} onClick={() => resend.mutate()}>
        Reenviar link
      </button>
    </Alert>
  )
}

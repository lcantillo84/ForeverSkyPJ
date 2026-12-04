import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { authKeys, fetchMe, login, loginTwoFactor, logout, type LoginResult, type Me, type Permission } from '../api/auth'
import { ApiError } from '../lib/http'

export function useMe() {
  return useQuery({
    queryKey: authKeys.me,
    queryFn: async (): Promise<Me | null> => {
      try {
        return await fetchMe()
      } catch (error) {
        if (error instanceof ApiError && error.status === 401) return null
        throw error
      }
    },
    staleTime: 5 * 60_000,
  })
}

export function useCan(permission: Permission): boolean {
  const { data } = useMe()
  return data?.permissions.includes(permission) ?? false
}

function useSignIn<T>(fn: (input: T) => Promise<LoginResult>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: (result) => {
      if (result.me) queryClient.setQueryData(authKeys.me, result.me)
    },
  })
}

export const useLogin = () => useSignIn(login)
export const useLoginTwoFactor = () => useSignIn(loginTwoFactor)

export function useLogout() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: logout,
    onSettled: () => {
      queryClient.clear()
      queryClient.setQueryData(authKeys.me, null)
    },
  })
}

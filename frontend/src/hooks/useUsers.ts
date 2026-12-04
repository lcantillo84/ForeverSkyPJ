import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { createUser, deleteUser, fetchUsers, resetPassword, updateUser, userKeys } from '../api/users'

export function useUsers() {
  return useQuery({ queryKey: userKeys.list(), queryFn: fetchUsers, staleTime: 60_000 })
}

function useUserMutation<TInput, TResult>(fn: (input: TInput) => Promise<TResult>) {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: fn, onSuccess: () => queryClient.invalidateQueries({ queryKey: userKeys.all }) })
}

export const useCreateUser = () => useUserMutation(createUser)
export const useUpdateUser = () => useUserMutation(updateUser)
export const useResetPassword = () => useUserMutation(resetPassword)
export const useDeleteUser = () => useUserMutation(deleteUser)

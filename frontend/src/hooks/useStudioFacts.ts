import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { addStudioFact, deleteStudioFact, fetchStudioFacts, studioFactKeys, updateStudioFact } from '../api/studioFacts'

export const useStudioFacts = () => useQuery({ queryKey: studioFactKeys.all, queryFn: fetchStudioFacts, staleTime: 60_000 })

function useFactMutation<T, V>(fn: (variables: V) => Promise<T>) {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: fn, onSuccess: () => queryClient.invalidateQueries({ queryKey: studioFactKeys.all }) })
}

export const useAddStudioFact = () => useFactMutation(addStudioFact)
export const useUpdateStudioFact = () => useFactMutation(updateStudioFact)
export const useDeleteStudioFact = () => useFactMutation(deleteStudioFact)

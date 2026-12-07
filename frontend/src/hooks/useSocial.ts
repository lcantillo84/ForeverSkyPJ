import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { addIdea, addLibraryPhoto, fetchLibrary, approvePost, approveWeek, createOwnPost, cancelPost, deleteIdea, fetchChannels, fetchDrafts, fetchIdeas, fetchPost, fetchPosted, fetchWeek, fillPictures, ideaToPost, movePost, planWeek, rejectPost, revisePost, saveVersion, schedulePost, socialKeys, suggestIdeas, undoVersion, uploadPhoto } from '../api/social'

export const useSocialChannels = () => useQuery({ queryKey: socialKeys.channels(), queryFn: fetchChannels, staleTime: 5 * 60_000 })
export const useSocialWeek = (week: string) => useQuery({ queryKey: socialKeys.week(week), queryFn: () => fetchWeek(week), staleTime: 30_000 })
export const useSocialIdeas = () => useQuery({ queryKey: socialKeys.ideas(), queryFn: fetchIdeas, staleTime: 30_000 })
export const useSocialPosted = () => useQuery({ queryKey: socialKeys.posted(), queryFn: fetchPosted, staleTime: 30_000 })
export const useUpcomingDrafts = () => useQuery({ queryKey: socialKeys.drafts(), queryFn: fetchDrafts, staleTime: 30_000 })
export const useLibrary = () => useQuery({ queryKey: socialKeys.library(), queryFn: fetchLibrary, staleTime: 5 * 60_000 })
export const useSocialPost = (id: string) => useQuery({ queryKey: socialKeys.post(id), queryFn: () => fetchPost(id), staleTime: 30_000 })

function useSocialMutation<T, V = void>(fn: (variables: V) => Promise<T>) {
  const queryClient = useQueryClient()
  return useMutation({ mutationFn: fn, onSuccess: () => queryClient.invalidateQueries({ queryKey: socialKeys.all }) })
}

export const usePlanWeek = () => useSocialMutation(planWeek)
export const useFillPictures = () => useSocialMutation(fillPictures)
export const useAddIdea = () => useSocialMutation(addIdea)
export const useDeleteIdea = () => useSocialMutation(deleteIdea)
export const useSuggestIdeas = () => useSocialMutation(suggestIdeas)
export const useIdeaToPost = () => useSocialMutation(ideaToPost)
export const useMovePost = () => useSocialMutation(movePost)
export const useApprovePost = () => useSocialMutation(approvePost)
export const useApproveWeek = () => useSocialMutation(approveWeek)
export const useCreateOwnPost = () => useSocialMutation(createOwnPost)
export const useCancelPost = () => useSocialMutation(cancelPost)
export const useRejectPost = () => useSocialMutation(rejectPost)
export const useRevisePost = () => useSocialMutation(revisePost)
export const useSaveVersion = () => useSocialMutation(saveVersion)
export const useUndoVersion = () => useSocialMutation(undoVersion)
export const useSchedulePost = () => useSocialMutation(schedulePost)
export const useUploadPhoto = () => useSocialMutation(uploadPhoto)
export const useAddLibraryPhoto = () => useSocialMutation(addLibraryPhoto)

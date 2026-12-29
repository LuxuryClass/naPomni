export interface UserProfile {
  id: string;
  email: string;
  name: string;
  lastName: string;
}

export interface DeactivationPlan {
  userId: string;
  blocked: { id: string; name: string }[];
  transfers: { teamId: string; name: string; successor: { userId: string; email: string } }[];
}

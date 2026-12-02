import { client } from "@/generated/api/client.gen";
import { getAuthToken } from "@/utils/msalInstance";

client.setConfig({ baseUrl: import.meta.env.VITE_API_BASE_URL, headers: { "x-api-key": import.meta.env.VITE_API_KEY } });

client.interceptors.request.use(async (request) => {
  if (new URL(request.url).pathname.includes("/public/")) return request;

  const token = await getAuthToken();
  if (token && !request.headers.has("Authorization")) request.headers.set("Authorization", `Bearer ${token}`);
  return request;
});
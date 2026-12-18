import { client } from "@/generated/api/client.gen";
import { config } from "@/utils/appConfig";
import { getAuthToken } from "@/utils/msalInstance";

client.setConfig({ baseUrl: config.api.baseUrl });

client.interceptors.request.use(async (request) => {
  if (new URL(request.url).pathname.includes("/public/")) return request;

  const token = await getAuthToken();
  if (token && !request.headers.has("Authorization")) request.headers.set("Authorization", `Bearer ${token}`);
  return request;
});
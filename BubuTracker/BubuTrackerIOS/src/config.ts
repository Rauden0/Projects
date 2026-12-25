// Match BubuTracker/BubuTracker/secrets.properties Auth0 values.
export const AUTH0_DOMAIN = "dev-i3qd8o60wg0vqltj.us.auth0.com";
export const AUTH0_CLIENT_ID = "shs1RoeMcENPWWMpcHbp1Ha9uZbBOXNf";
export const AUTH0_AUDIENCE = "https://api.bubutracker";

// Set EXPO_PUBLIC_API_BASE_URL (for example in .env.local) to the LAN IP or ngrok URL of
// the API — Expo Go cannot use localhost/adb reverse.
export const API_BASE_URL =
  process.env.EXPO_PUBLIC_API_BASE_URL || "http://192.168.0.209:8080/api/v1";

export const MARKER_COLORS = [
  "#FF9800",
  "#E91E63",
  "#8E24AA",
  "#3949AB",
  "#00897B",
  "#43A047",
  "#F4511E",
  "#6D4C41",
];

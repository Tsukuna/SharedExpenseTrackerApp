/** @type {import('tailwindcss').Config} */
module.exports = {
  content: [
    "./Views/**/*.cshtml",
    "./wwwroot/js/**/*.js",
    "./Helpers/**/*.cs"
  ],
  darkMode: "class",
  theme: {
    extend: {
      fontFamily: {
        sans: ['Inter', 'system-ui', '-apple-system', 'BlinkMacSystemFont', 'Segoe UI', 'Roboto', 'Helvetica Neue', 'sans-serif'],
      },
      colors: {
        // Keep brand alias aligned with primary palette for existing views
        brand: {
          50: "#E0F7F4",
          100: "#B2EBF2",
          200: "#80DEEA",
          300: "#4DD0E1",
          400: "#26C6DA",
          500: "#00BFA5",
          600: "#00ACC1",
          700: "#00897B",
          800: "#00695C",
          900: "#004D40",
          950: "#00332C",
        },
        // Brand Colors
        primary: {
          DEFAULT: "#00BFA5",
          dark: "#00897B",
          light: "#64FFDA",
          50: "#E0F7F4",
          100: "#B2EBF2",
          200: "#80DEEA",
          300: "#4DD0E1",
          400: "#26C6DA",
          500: "#00BFA5",
          600: "#00ACC1",
          700: "#00897B",
          800: "#00695C",
          900: "#004D40",
        },
        secondary: {
          DEFAULT: "#2196F3",
          dark: "#1565C0",
          light: "#64B5F6",
          50: "#E3F2FD",
          100: "#BBDEFB",
          200: "#90CAF9",
          300: "#64B5F6",
          400: "#42A5F5",
          500: "#2196F3",
          600: "#1E88E5",
          700: "#1976D2",
          800: "#1565C0",
          900: "#0D47A1",
        },
        accent: {
          DEFAULT: "#00E5FF",
          dark: "#00B8D4",
          light: "#84FFFF",
        },

        // Neutrals
        background: {
          DEFAULT: "#F8FAFC",
          dark: "#0F172A",
        },
        surface: {
          DEFAULT: "#FFFFFF",
          2: "#F1F5F9",
          dark: "#1E293B",
          "dark-2": "#334155",
        },
        border: {
          DEFAULT: "#E2E8F0",
          dark: "#475569",
        },

        // Text
        text: {
          DEFAULT: "#0F172A",
          secondary: "#64748B",
          muted: "#94A3B8",
          dark: "#F8FAFC",
          "dark-secondary": "#94A3B8",
          "dark-muted": "#64748B",
        },

        // Semantic
        success: {
          DEFAULT: "#10B981",
          light: "#34D399",
          dark: "#059669",
        },
        warning: {
          DEFAULT: "#F59E0B",
          light: "#FBBF24",
          dark: "#D97706",
        },
        error: {
          DEFAULT: "#EF4444",
          light: "#F87171",
          dark: "#DC2626",
        },
        info: {
          DEFAULT: "#3B82F6",
          light: "#60A5FA",
          dark: "#2563EB",
        },
      },

      backgroundImage: {
        "gradient-primary": "linear-gradient(135deg, #00BFA5 0%, #2196F3 100%)",
        "gradient-logo": "linear-gradient(135deg, #00BFA5 0%, #26C6DA 25%, #42A5F5 75%, #1E88E5 100%)",
        "gradient-soft": "linear-gradient(135deg, #E0F7F4 0%, #E3F2FD 100%)",
      },

      boxShadow: {
        soft: "0 1px 2px 0 rgba(15, 23, 42, 0.04), 0 4px 12px -2px rgba(15, 23, 42, 0.03)",
        primary: "0 1px 2px 0 rgba(0, 191, 165, 0.12)",
        secondary: "0 1px 2px 0 rgba(33, 150, 243, 0.12)",
        card: "0 1px 3px 0 rgba(15, 23, 42, 0.04)",
      },
    },
  },
  plugins: [],
};

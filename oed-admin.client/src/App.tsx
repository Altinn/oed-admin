import React, { useEffect } from "react";
import { Routes, Route, Outlet, Navigate, useLocation, useNavigate } from "react-router-dom";
import Home from "./components/Home";
import EstateDetails from "./components/estateDetails";
import {
  Avatar,
  Button,
  Dropdown,
  Heading,
  Paragraph,
  Switch,
} from "@digdir/designsystemet-react";
// import type { WhoAmIResponse } from "./types/IEstate";
// import { useQuery } from "@tanstack/react-query";
import { DoorOpenIcon } from "@navikt/aksel-icons";
import DeclarationPdfMigration from "./components/declarationPdfMigration";
import EstateCount from "./components/estateCount";
import OedModelMigration from "./components/oedModelMigration";
import {
  AuthenticatedTemplate,
  MsalAuthenticationTemplate,
  useMsal,
  type MsalAuthenticationResult,
} from "@azure/msal-react";
import { InteractionType, type AccountInfo } from "@azure/msal-browser";
import { hasRole } from "./utils/msalUtils";
import RestrictedHome from "./components/RestrictedHome";
import { msalScopes } from "./msal";
import { forgetLoginHint, loginHintRequest } from "./auth/loginHint";
import EnvironmentInformation from "./components/environmentInformation";
import AuthRedirect from "./components/authRedirect";
import NotFound from "./components/notFound";

export default function App() {
  const [darkMode, setDarkMode] = React.useState<boolean>(
    localStorage.getItem("darkMode") === "true",
  );

  const { instance } = useMsal();
  const location = useLocation();
  const navigate = useNavigate();
  const account = instance.getActiveAccount() as AccountInfo;
  const isAdmin = hasRole(account, "Admin");
  const isReader = hasRole(account, "Read");

  useEffect(() => {
    const bodyDiv = document.getElementById("body");
    if (bodyDiv) {
      bodyDiv.setAttribute("data-color-scheme", darkMode ? "dark" : "light");
    }
  }, [darkMode]);

  const handleChange = (event: React.ChangeEvent<HTMLInputElement>) => {
    const isDarkMode = event.target.checked;
    const bodyDiv = document.getElementById("body");
    if (!bodyDiv) {
      return;
    }
    bodyDiv.setAttribute("data-color-scheme", isDarkMode ? "dark" : "light");
    setDarkMode(isDarkMode);
    localStorage.setItem("darkMode", isDarkMode ? "true" : "false");
  };

  const logoutUser = () => {
    forgetLoginHint();
    instance.logoutRedirect({
      account: account,
      logoutHint: account?.loginHint,
    });
  };

  const Layout = () => {
    return (
      <AuthenticatedTemplate>
        <header className="header" data-size="sm">
          <div className="flex-col">
            <Heading level={1}>
              DD Admin
            </Heading>
          </div>
          <EnvironmentInformation
            environment={import.meta.env.VITE_ENVIRONMENT}
          />
          <Dropdown.TriggerContext>
            <Dropdown.Trigger variant="tertiary" style={{ padding: "var(--ds-size-1)" }}>
              <Avatar
                data-size="sm"
                data-color="neutral"
                aria-label={account?.name || "Username"}
              />
            </Dropdown.Trigger>
            <Dropdown>
              <Dropdown.Heading>{account?.name}</Dropdown.Heading>
              <Dropdown.List>
                <Dropdown.Item style={{ padding: "var(--ds-size-2) var(--ds-size-4)" }}>
                  <Switch
                    label="Mørk modus"
                    position="end"
                    checked={darkMode}
                    onChange={handleChange}
                    id="dark-mode"
                  />
                </Dropdown.Item>
                <Dropdown.Item>
                  <Dropdown.Button onClick={logoutUser}>
                    <DoorOpenIcon />
                    Logg ut!
                  </Dropdown.Button>
                </Dropdown.Item>
              </Dropdown.List>
              {/* Layout is shared with the reader route tree, so the admin
                  section must stay behind the isAdmin guard. */}
              {isAdmin && (
                <>
                  <Dropdown.Heading>Administrasjon</Dropdown.Heading>
                  <Dropdown.List>
                    <Dropdown.Item>
                      <Dropdown.Button
                        onClick={() => navigate("/maintenance/declarationpdfmigration")}
                      >
                        Migrering av skifteerklæring
                      </Dropdown.Button>
                    </Dropdown.Item>
                    <Dropdown.Item>
                      <Dropdown.Button onClick={() => navigate("/maintenance/estatecount")}>
                        Telling av dødsbo
                      </Dropdown.Button>
                    </Dropdown.Item>
                    <Dropdown.Item>
                      <Dropdown.Button onClick={() => navigate("/maintenance/oedmodel")}>
                        OED_M-migrering
                      </Dropdown.Button>
                    </Dropdown.Item>
                  </Dropdown.List>
                </>
              )}
            </Dropdown>
          </Dropdown.TriggerContext>
        </header>
        <main className="container" style={{ maxWidth: 1920 }}>
          <Outlet />
        </main>
      </AuthenticatedTemplate>
    );
  };

  const roleBasedRoutes = () => {
    if (isAdmin) {
      return (
        <Routes>
          <Route path="/" element={<Layout />}>
            <Route path="/restrictedSearch" element={<RestrictedHome />} />
            <Route index element={<Home />} />
            <Route path="/estate/:id" element={<EstateDetails />} />
            <Route
              path="/maintenance/declarationpdfmigration"
              element={<DeclarationPdfMigration />}
            />
            <Route
              path="/maintenance/estatecount"
              element={<EstateCount />}
            />
            <Route
              path="/maintenance/oedmodel"
              element={<OedModelMigration />}
            />
            <Route path="*" element={<NotFound />} />
          </Route>
        </Routes>
      );
    }

    if (isReader) {
      return (
        <Routes>
          <Route
            path="/"
            element={
              <>
                <Layout />
                <Navigate to="/restrictedSearch" replace={true} />
              </>
            }
          >
            <Route
              path="/restrictedSearch"
              index
              element={<RestrictedHome />}
            />
            <Route path="*" element={<NotFound />} />
          </Route>
        </Routes>
      );
    }

    // Not wrapped in UnauthenticatedTemplate: a signed-in user without an app role *is*
    // authenticated, so that wrapper rendered nothing and they were left with a blank page.
    return (
      <main className="container" style={{ maxWidth: 1600 }}>
        <Paragraph>
          Du har ikke tilgang til denne applikasjonen. Kontakt systemansvarlig.
        </Paragraph>
      </main>
    );
  };

  // MSAL's redirectUri is served index.html, so the SPA mounts here after every interactive
  // login. Handle it before MsalAuthenticationTemplate gets a chance to start a competing login:
  // loginRedirect defaults its return page to the current URL, so a login fired from /redirect
  // makes Entra send the user straight back to /redirect - the blank page that never resolves.
  if (location.pathname === "/redirect") {
    return <AuthRedirect />;
  }

  // Deliberately no `prompt: "none"`. msal-react forwards this same request object into the
  // *interactive* loginRedirect when the silent call fails, so a dead Entra session answers
  // login_required - and MsalAuthenticationTemplate checks `error` before `isAuthenticated`,
  // replacing the whole app with an error screen it never retries out of.
  // loginHintRequest falls back to our own stored hint when MSAL's cache has lost the account
  // (e.g. after a browser restart), so a returning user skips the account picker.
  const authRequest = { scopes: msalScopes.api, ...loginHintRequest(account) };

  return (
    <MsalAuthenticationTemplate
      interactionType={InteractionType.Redirect}
      authenticationRequest={authRequest}
      errorComponent={(authResult: MsalAuthenticationResult) => (
        <main className="container" style={{ maxWidth: 1600 }}>
          <Heading level={1} data-size="md">
            Innlogging feilet
          </Heading>
          <Paragraph data-size="sm" style={{ marginTop: "var(--ds-size-2)" }}>
            {authResult.error?.errorCode}
          </Paragraph>
          <Button
            style={{ marginTop: "var(--ds-size-4)" }}
            onClick={() =>
              void instance.loginRedirect({ scopes: msalScopes.api, ...loginHintRequest(account) })
            }
          >
            Logg inn på nytt
          </Button>
        </main>
      )}
      loadingComponent={() => <Paragraph>Laster … Vennligst vent.</Paragraph>}
    >
      {roleBasedRoutes()}
    </MsalAuthenticationTemplate>
  );
}

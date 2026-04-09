# Shortly

`Shortly` is a URL shortener platform with a web portal for creating short links, generating QR codes, and tracking usage statistics. The system is intended to support predefined short domains, secure user access with SSO, and analytics dashboards for shortened and visited URLs.

## Project Goals

- Shorten long URLs using predefined domains
- Generate QR codes for provided URLs
- Store all shortened URLs for tracking and reporting
- Provide a separate page for search, statistics, and dashboards
- Support secure sign-in with SSO
- Deliver end-to-end UI coverage with Playwright

## Core Features

### URL Shortening
- Accept a long URL from the user
- Generate a short URL using one of the predefined domains
- Persist the short URL mapping in the database
- Allow later lookup and redirection

### QR Code Generation
- Generate a QR code for each submitted URL or created short link
- Make QR codes downloadable and easy to share

### Search and Statistics
- Store all created short URLs and usage events
- Provide a dedicated page for:
  - searching shortened URLs
  - viewing usage history
  - inspecting key metrics
  - displaying dashboards for created and visited links

### Security
- Support SSO-based authentication
- Restrict administrative and reporting capabilities to authenticated users

### Quality
- Cover the UI with end-to-end tests using Playwright

## Proposed Technology Stack

- Frontend: `React`
- Backend: `.NET Core Web API`
- Database: `Microsoft SQL Server`
- End-to-end testing: `Playwright`
- Authentication: `SSO`

## High-Level Architecture

### Frontend
The `React` application will provide:
- URL submission forms
- short link management views
- QR code preview and download
- search and dashboard pages
- authenticated user experience through SSO

### Backend
The `.NET Core Web API` will be responsible for:
- validating incoming URLs
- generating unique short codes
- selecting from predefined domains
- creating QR code data
- exposing analytics and search endpoints
- handling authentication and authorization integration

### Database
`MSSQL` will store:
- original URLs
- shortened URLs and short codes
- selected domains
- creation metadata
- visit events for analytics
- audit and reporting data

## Functional Requirements

1. Users can submit a long URL for shortening.
2. The system uses predefined domains when creating short links.
3. The system generates a unique short code.
4. The system stores each shortened URL in the database.
5. Users can generate a QR code for a provided URL or short URL.
6. The system tracks visits to shortened URLs.
7. Users can search created links from a dedicated page.
8. Users can view statistics and dashboards for shortened and used URLs.
9. Users authenticate through SSO for secured features.
10. The UI flow is covered by Playwright end-to-end tests.

## Non-Functional Requirements

- Secure authentication and authorization
- Reliable redirect performance
- Scalable link and visit storage
- Clear analytics and dashboard experience
- Maintainable API and frontend structure
- Safe error handling with proper logging and user-safe responses

## Recommended Improvements to the Specification

The current specification is a good starting point, but these clarifications would improve delivery quality:

### Clarify Domain Rules
- Define whether users choose a domain or the system assigns one automatically
- Define whether domains are environment-specific or tenant-specific
- Define how inactive or deprecated domains are handled

### Clarify Link Behavior
- Specify whether custom aliases are supported
- Specify whether links can expire
- Specify whether links can be disabled or deleted
- Specify how duplicate long URLs should be handled

### Clarify Analytics Scope
- Define which metrics are required, such as:
  - total links created
  - total clicks
  - unique visitors
  - last visit date
  - top domains
  - top creators
- Define dashboard filters such as date range, domain, owner, and status

### Clarify Security Model
- Define SSO provider requirements
- Define user roles, such as admin, editor, and viewer
- Define which pages and actions require authentication

### Clarify QR Code Requirements
- Specify image formats to support
- Specify whether QR codes should point to the original URL or the shortened URL
- Specify whether QR codes should be regenerated or cached

## Suggested New Features

### Custom Short Aliases
Allow users to define a custom short code when available.

### Link Expiration
Allow links to expire on a selected date or after a maximum number of visits.

### Link Management
Allow users to edit metadata, deactivate links, or archive old links.

### Advanced Analytics
Add insights such as referrer, browser, device type, country, and trend charts.

### Bulk Operations
Support bulk URL shortening through file upload or batch API requests.

### API Access
Expose secured API endpoints or API keys for system-to-system shortening.

### Notifications
Notify owners about unusual traffic spikes, expired links, or failed redirects.

### Custom Branding
Support branded QR codes, branded domains, and organization-specific themes.

### Rate Limiting and Abuse Protection
Protect the platform from spam, malicious URLs, and excessive traffic.

### Audit Trail
Track who created, updated, disabled, or deleted a link.

## Suggested Roadmap

### Phase 1
- URL shortening
- predefined domain support
- redirect handling
- MSSQL persistence
- basic QR code generation

### Phase 2
- SSO integration
- search page
- basic dashboards
- Playwright end-to-end coverage

### Phase 3
- advanced analytics
- link lifecycle management
- custom aliases
- notifications and governance features

## Initial Success Criteria

- Users can create and open shortened URLs successfully
- QR code generation works for active links
- All links and usage events are stored in `MSSQL`
- Search and dashboard pages show meaningful data
- SSO protects secured application areas
- Main user journeys are covered by `Playwright` tests

## Notes

This document can serve as the initial product and technical overview for the repository. As implementation starts, it should be expanded with setup instructions, local development steps, deployment guidance, API contracts, and testing commands.

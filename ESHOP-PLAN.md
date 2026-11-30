# E-shop and website plan

One website that presents the desk and the boxes, holds the video tutorials and the downloads, and sells the
boxes. Worked out in a discussion on 30 November 2026; nothing of it is built yet.

The product's new name is **Lunet** (decided on 30 November 2026; see The name). Lumenet can't be used,
because Lumenet Kft. holds it as a trademark.

## Decided

| Topic | Decision |
|---|---|
| Name | Lunet (see The name) |
| Seller | Code Hero s. r. o. (codehero.sk), a Slovak VAT payer |
| One site | presentation, video tutorials, downloads and the shop, in English and Slovak |
| Hosting | Websupport, in the existing bundle; its free domain slot gets the product's domain |
| Stack | Angular for the pages, PHP for the shop's API, like book-keeping |
| Payment | bank transfer only, in euros only, with a PAY by square code; no cards, no cash on delivery |
| Shipping | Packeta only: pickup points (Z-BOX lockers too) and Packeta's home delivery |
| Countries | Slovakia and Czechia |
| Stock | none; each product is "available" or "not available now", with a delivery time |
| Products | assembled boxes first; kits of box 0 and box 1 later |
| Customers | guest checkout, no accounts |
| Invoices | the shop issues and keeps them; book-keeping downloads them, one way |
| Tutorials | on YouTube, embedded so that YouTube loads only when someone presses play |
| Downloads | the private repository's CI uploads the desk program by SFTP, with a signed manifest |

## The site

- **Home and product pages:** what the desk does, the boxes with their renders and specs, what comes in the
  box, price and availability, and the manufacturer and safety details the GPSR asks for.
- **Tutorials:** a page of YouTube videos. Each shows a picture and a play button, and YouTube loads only after
  the click. With nothing else tracking visitors, the site needs no cookie banner.
- **Downloads:** the desk program for Windows and for Linux and the Raspberry Pi, release notes and checksums.
  The manual (MANUAL.md) as pages, in English only at first.
- **Shop:** cart, checkout, the payment page, and the forms to withdraw and to complain.
- **Legal pages:** terms, complaint rules, withdrawal information with the model form, privacy policy,
  shipping and payment, company details.
- **Admin pages** for the owner: orders with Paid and Shipped, refunds, products and their availability.

Every page comes in Slovak and English (`/sk/...` and `/en/...`), except the manual at first. The domain is
the product's own, bought in the bundle's free slot: .com if it is free, otherwise .eu or .sk. Until then the
site can run under codehero.sk.

## Building it

- **Pages:** Angular builds them on the PC as plain HTML (prerendered), so search engines read them, and they
  are uploaded by SFTP.
- **API:** PHP 8.4 without a framework, like book-keeping, under `/api`. Everything happens on a request, and
  cron does what has to wait (reminders, unpaid orders).
- **Database:** SQLite like book-keeping if the hosting has it, otherwise the bundle's MariaDB.
- **PDFs:** Dompdf, since a shared host has no Chrome.
- **Taken from book-keeping:** the invoice totals, the invoice layout, PAY by square with its encoder, and the
  Slovak texts.
- **Emails:** from a mailbox on the product's domain (or codehero.sk) through Websupport's SMTP, with SPF, DKIM
  and DMARC set.
- **Admin login:** a password and a one-time code from an authenticator app.
- **Repository:** a new private repository for the site.

## An order

1. **Checkout:** contact details, the invoice address (company fields optional), a Packeta pickup point
   (chosen in Packeta's widget) or a home address, and agreement to the terms. Prices include VAT, and shipping
   is shown before the order is sent. The final button says the order means paying ("Objednať s povinnosťou
   platby").
2. **Payment request,** on the page and by email: the amount in euros, IBAN and BIC, the variable symbol
   (the order number: digits only, at most 10) and a PAY by square code. Czech banking apps don't read PAY by
   square, so Czech customers type the same details as a SEPA payment in euros. A QR code that Czech apps
   read gets tested with a few of them before launch. The same email carries the terms and the withdrawal
   information.
3. **Paid:** when the money is in the company account, the owner opens the order, checks that the full amount
   arrived and presses Paid (the payment date, today by default). A short amount means the customer sent
   crowns or a SWIFT payment. The shop then issues the invoice dated with the payment, keeps it and emails
   it.
4. **Shipped:** the owner presses Shipped. The shop creates the parcel through Packeta's API and gives its
   label, and the customer gets the tracking link.
5. **Unpaid:** a reminder after 7 days, and the order is cancelled after 14 days with an email. The numbers
   can be tuned.

Later, book-keeping could press Paid itself when it finds the variable symbol among the bank movements. That
would be a tiny second direction, carrying only "order N is paid".

## Products

- Each product has a price with VAT, the switch "available" / "not available now", a delivery time ("ships
  within N days of payment"), weight and size for Packeta, photos, its safety notes, and its documents
  (manual, declaration of conformity).
- No stock counts. A counter for the kits can come later, if they ever sell faster than they are made.
- Assembled boxes first. The kits of box 0 and box 1 come once their CE questions are clear.

## Withdrawal and complaints

The law as of November 2026.

**Withdrawal:** 14 days without giving a reason.
- Since 19 June 2026 the site needs a button "Odstúpiť od zmluvy tu" ("Withdraw from the contract here"),
  reachable for the whole 14 days. It leads to a short form (the order, name, email, and the IBAN for the
  refund) and a confirm button, and the customer gets an email with the date and time.
- The refund goes back within 14 days by bank transfer, with a credit note. It may wait until the box is back,
  or until the customer shows that it is on its way.
- The customer pays for the return if the terms say so.
- Companies have no right of withdrawal.

**Complaints (reklamácia):** 24 months.
- Since 31 July 2026, if the customer chooses repair, the period grows by 12 months.
- A form (the order, a description, photos). The confirmation goes out by email at once, and the complaint is
  settled within 30 days.
- Boxes come back through Packeta, for withdrawals and complaints alike.

## Invoices and book-keeping

- The shop issues every invoice and credit note itself and keeps them for 10 years. They get a number series
  of their own, so their numbers never meet book-keeping's.
- **Book-keeping downloads them** with a read-only key when you press Aktualizovať, the same way it fetches the
  bank movements. It files them under their month, and the closing pairs them with the payments by the variable
  symbol. Nothing goes back to the shop.
- **Peppol:** from 1 January 2027, invoices to Slovak VAT payers go through Peppol. Book-keeping already sends
  them, so all Peppol work stays there. For these buyers the Peppol invoice is the invoice, and the shop's
  email carries only a copy (to confirm with the accountant).
- **Institutions** that need a quote or an invoice before paying are invoiced from book-keeping, as now. So are
  companies from other EU countries with a VAT number, which buy without VAT: their number is checked in VIES,
  and the sale goes into the summary statement. The checkout sends both to an email address. The shop can learn
  these cases later.
- **Book-keeping online:** when it moves to a codehero.sk subdomain, the download stays the same. Its own login
  and the bank's new redirect address are book-keeping's work.

## Downloads and updates

- The desk program stays a free download, and only the boxes are sold.
- The release workflow of the private repository (`.github/workflows/release.yml`) uploads each release by SFTP
  into one folder of the site, with an account that can reach only that folder.
- With it goes a manifest: the version, and each file with its size and SHA-256. It is signed with ECDSA,
  which .NET has built in. The private key lives in the repository's secrets, and the public key is built into
  the desk program.
- The update check in About (`backend/DmxBox.Server/Update/AppUpdate.cs`) reads that manifest instead of the
  GitHub releases API, and checks the signature and the hash before the program swaps itself. Someone who
  breaks into the hosting then can't push a bad exe to every desk.
- The site keeps only the last few versions: one release is about 160 MB with the Linux archives.
- **Before the repository goes private:** existing desks ask api.github.com for the latest release, and a
  private repository answers them nothing. Publish one bridge release first, still from the public repository,
  whose update check already reads the site. Desks that miss it are updated by hand once.
- **The rename to Lunet** is a round of its own: the exe and its tray, the folders with settings and shows
  (existing installs keep their data), the Linux paths, the OSC addresses, and the file name the update check
  looks for.

## The name

What it has to be, from the discussion:
- It says light, sounds international, and sounds soft like Lumenet (three syllables).
- It is read the same in English and Slovak, so whoever hears it writes it right, as with "lumen". English
  decides the vowels: u only after l or r (lu, ru), e and i only before a consonant (men, lin), and a only as
  the last letter. "Lamp" fails this test, because English reads it as "lemp".
- Its letters sound the same in Slovak, English and German: no c, ch, sh, th, ph, w, y, j, q, x or z, and no
  double letters.
- It doesn't start with Lumen, Lumi or Lux (LumenRadio and Luminex are big names in DMX).
- Its domain is free: .com ideally, otherwise .eu or .sk.
- It is clear in TMview (classes 9 and 11) and in a search for lighting products.
- It is settled before anything is printed, because the CE declaration, the label, the box, the manual and the
  domain all carry it.

**The name is Lunet**, from lunette, the half-moon window that lets light in (in Polish a luneta is a
telescope, in Dutch a lunet is a fort). What was checked on 30 November 2026:
- No lighting or DMX product has the name; only small software uses turned up (a data company, a movie tracker
  app, a developer name on Google Play).
- TMview finds no LUNET mark (searched for exactly that word). The US records that a web search reaches show
  no live LUNET either; the nearest live one there is LUNETTE in class 9.
- lunet.sk looks free. lunet.com has been held since 1998, and .eu, .cz, .net, .org, .io and .app are taken.
  getlunet.com, lunetdesk.com, lunetlight.com and lunet.lighting look free.
- The real risk: LUMENET is a registered word mark of Lumenet Kft., a Hungarian company that sells lights and
  switches for homes. Its registrations, as TMview showed them on 30 November 2026:
  - EU trademark 016008741, classes 9, 11 and 35. It expires on 9 December 2026 unless renewed, and late
    renewal is possible until 9 June 2027. EUIPO sent the expiry notice in May 2026, and it wasn't renewed yet.
  - Hungarian trademark 251020, the same classes, registered in August 2026 and valid until 2036, for Hungary
    only.
  - A UK copy of the EU mark, also expiring on 9 December 2026.
  In class 9 they list LEDs and electric light dimmers; the rest is lights (class 11) and advertising and order
  handling (class 35). Dimmers are the nearest thing to a lighting desk in those lists. Lunet is Lumenet without
  one syllable, with the same beginning and the same end, and offices weigh the beginning most. So while the EU
  mark lives, a LUNET filing in class 9 could well draw an opposition.
- What would make it safer: if the EU mark lapses, only the Hungarian one is left. A Slovak or a Czech
  trademark for Lunet wouldn't meet it at all, since a national mark can be opposed only with marks valid in that
  country, and an EU filing could be opposed only with the Hungarian mark. A coexistence agreement is the other
  way.

**The decision (30 November 2026): Lunet**, without waiting for the EU mark's fate. The owner accepts the risk
that remains while that mark lives. The other path, keeping Lumenet if the EU mark lapses, was dropped: the
answer would come only on 9 June 2027 (a late renewal counts from the day after expiry), Hungary would stay
closed until 2036, only Slovak and Czech trademarks would be possible, and Lumenet Kft. could file again at any
time.

The EU mark's fate still matters for Lunet: if it isn't renewed by 9 June 2027, only the Hungarian mark is left,
and if it is renewed without class 9, the risk shrinks a lot.

Next steps:
1. Send the three TMview exports to a Slovak patent attorney: Lunet next to LUMENET in class 9, whether to file
   in the EU or in Slovakia and Czechia (the Hungarian mark can't oppose those), and when.
2. After 9 December 2026, look in TMview whether the EU mark was renewed (its expiry date then moves to 2036).
   If it wasn't, look again after 9 June 2027.
3. Buy lunet.sk in the bundle's free slot and getlunet.com or lunetdesk.com, and file LUNET in class 9 only, as
   the attorney advises. Class 9 covers the desk program and the boxes, while class 11 (lights) would only bring
   it nearer to Lumenet Kft.'s goods. After publication, anyone has three months to oppose.
4. Make the repository private before Lunet goes public, so its history under the name Lumenet is out of view.
5. Rename the desk program (see Downloads and updates).

If the attorney advises against Lunet while the EU mark lives, the next name keeps what Lunet has (short, starts
with Lu, read the same in English and Slovak) but ends differently, away from -net.

## Before the first sale

Not website work, but nothing is sold before these are done:
- **CE for each box:** EMC and RoHS, a declaration of conformity and technical documentation. The low-voltage
  rules don't apply at USB voltage.
- **Electrical waste (WEEE):** register as a producer through a producer responsibility organization (OZV), and
  ask it about the shipping packaging too.
- **Product safety (GPSR):** each product page shows the manufacturer (name, address, email), the type, and
  safety notes in Slovak.
- **Trades:** check that the company's registered trades cover selling to consumers and making the devices.
- **Lawyer:** have a Slovak lawyer check the terms, the complaint rules and the privacy policy once. The EU's
  ODR platform closed in July 2025, so the terms no longer link to it, but the ADR information stays.
- **Accountant:**
  - that bank transfers need no eKasa
  - that the invoice is dated with the payment
  - Peppol for the shop's invoices
  - companies from other EU countries
  - the €10,000 a year limit on sales to consumers in other EU countries; above it, Czech VAT goes through OSS
- **Packeta:** a business account and its API key.

## Order of work

1. **Lunet's domains and trademark,** after the attorney's view, with the paperwork above running alongside
   everything else.
2. **Presentation, tutorials and downloads:** the pages in both languages, product pages without buying, the
   downloads with the signed manifest, the update check moved to the site, the bridge release.
3. **The shop:** products and availability, cart, checkout, the payment request with PAY by square, Paid with
   the invoice and the emails, unpaid orders, the legal pages.
4. **Packeta:** the widget, parcels and labels from the admin pages, tracking.
5. **Withdrawal and complaints:** the button and its form, the complaint form, credit notes.
6. **Book-keeping:** downloading invoices and credit notes (in the book-keeping repository), and Peppol for
   Slovak VAT payers.

Later, if needed: book-keeping presses Paid itself, a card gateway if Czech customers hesitate, the kits, more
countries, a second carrier.

## Open

- A Slovak patent attorney's view on Lunet next to LUMENET; then the domains and the trademark.
- Whether the EU trademark LUMENET is renewed (known by 9 June 2027 at the latest).
- In the bundle: PHP 8.4, SSH or SFTP, cron, SQLite or MariaDB, a mailbox, and room for the downloads.
- A QR code that Czech banking apps read, to test.
- The accountant's and the lawyer's answers above.

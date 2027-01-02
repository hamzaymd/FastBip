/**
 * Translations for the app UI.
 *
 * English is the source language, so the English text is also the lookup key.
 * A missing entry falls back to the English text, which keeps the app usable
 * while a screen is still being translated.
 *
 * Placeholders use {name} and are filled from the `vars` argument.
 */
export type Language = 'en' | 'fr' | 'ar'

export const LANGUAGES: { code: Language; label: string; native: string }[] = [
  { code: 'en', label: 'English', native: 'English' },
  { code: 'fr', label: 'French', native: 'Français' },
  { code: 'ar', label: 'Arabic', native: 'العربية' },
]

type Table = Record<string, string>

const fr: Table = {
  // Shell and navigation
  'Order workspace': 'Espace de travail',
  'Signed in as': 'Connecté en tant que',
  'Signed in': 'Connecté',
  'No email on this session': 'Aucun e-mail sur cette session',
  'Sign out': 'Se déconnecter',
  Workspace: 'Espace de travail',
  Account: 'Compte',
  Administration: 'Administration',
  Dashboard: 'Tableau de bord',
  Orders: 'Commandes',
  Business: 'Entreprise',
  Profile: 'Profil',
  Users: 'Utilisateurs',
  Tenants: 'Locataires',
  'Switch to light theme': 'Passer au thème clair',
  'Switch to dark theme': 'Passer au thème sombre',
  'Open navigation': 'Ouvrir la navigation',
  'Close navigation': 'Fermer la navigation',
  Navigation: 'Navigation',
  'Main': 'Principal',
  Language: 'Langue',
  Admin: 'Administrateur',
  Owner: 'Propriétaire',
  Employee: 'Employé',
  Guest: 'Invité',

  // Access control
  'This page is restricted to administrators.':
    "Cette page est réservée aux administrateurs.",
  'Stores and business settings are managed by the owner (or an administrator).':
    "Les magasins et les réglages de l'entreprise sont gérés par le propriétaire (ou un administrateur).",
  'Back to dashboard': 'Retour au tableau de bord',
  'Page not found': 'Page introuvable',
  'The page you are looking for does not exist.':
    "La page que vous cherchez n'existe pas.",
  'An unexpected error occurred.': 'Une erreur inattendue est survenue.',

  // Auth
  'Sign in': 'Se connecter',
  'Open your workspace with your email or username.':
    'Ouvrez votre espace de travail avec votre e-mail ou votre nom d’utilisateur.',
  'No account yet?': 'Pas encore de compte ?',
  'Create one': 'Créer un compte',
  'Email or username': 'E-mail ou nom d’utilisateur',
  Password: 'Mot de passe',
  'Enter your email or username and your password.':
    'Saisissez votre e-mail ou nom d’utilisateur et votre mot de passe.',
  'Demo workspace': 'Espace de démonstration',
  'Fill demo credentials': 'Remplir les identifiants de démo',
  'Create your account': 'Créer votre compte',
  'New accounts start as the business owner. You can create your business after signing in.':
    "Les nouveaux comptes commencent comme propriétaire. Vous pouvez créer votre entreprise après la connexion.",
  'Already registered?': 'Déjà inscrit ?',
  'Registration successful.': 'Inscription réussie.',
  'Sign in to continue.': 'Connectez-vous pour continuer.',
  'Go to sign in': 'Aller à la connexion',
  'Joining a team as an employee? Your manager creates your account and gives you the password — you do not need to sign up here.':
    "Vous rejoignez une équipe comme employé ? Votre responsable crée votre compte et vous donne le mot de passe. Vous n'avez pas besoin de vous inscrire ici.",
  'First name': 'Prénom',
  'Last name': 'Nom',
  'Business name (optional)': "Nom de l'entreprise (facultatif)",
  'Your workspace name. You can change it later.':
    "Le nom de votre espace de travail. Vous pouvez le modifier plus tard.",
  Email: 'E-mail',
  Username: "Nom d'utilisateur",
  'At least 12 characters, with a digit and a symbol.':
    'Au moins 12 caractères, avec un chiffre et un symbole.',
  'Confirm password': 'Confirmer le mot de passe',
  'Create account': 'Créer le compte',
  'First name is required.': 'Le prénom est obligatoire.',
  'Last name is required.': 'Le nom est obligatoire.',
  'Enter a valid email address.': 'Saisissez une adresse e-mail valide.',
  'The username must be at least 3 characters long.':
    "Le nom d'utilisateur doit comporter au moins 3 caractères.",
  'The password must be at least 12 characters long.':
    'Le mot de passe doit comporter au moins 12 caractères.',
  'The password must contain a digit.': 'Le mot de passe doit contenir un chiffre.',
  'The password must contain a non-alphanumeric character.':
    'Le mot de passe doit contenir un caractère non alphanumérique.',
  'The passwords do not match.': 'Les mots de passe ne correspondent pas.',

  // Brand panel
  'Take the order, hand over a QR, let the phone do the calling.':
    'Prenez la commande, remettez un QR code, laissez le téléphone prévenir.',
  'Number pad, live order board and customer QR in one screen.':
    'Pavé numérique, tableau des commandes en direct et QR client sur un seul écran.',
  'Customers follow their order without an account.':
    'Les clients suivent leur commande sans compte.',
  'Stores and staff managed per business, from one login.':
    'Magasins et personnel gérés par entreprise, avec une seule connexion.',
  'Restaurant order workspace': 'Espace de commandes pour restaurant',

  // Profile
  'Your account details and password.': 'Les détails de votre compte et votre mot de passe.',
  'The API only exposes stored profile details to administrators, so your saved first and last name are not shown here. Enter them to update your profile.':
    "L'API ne montre les détails du profil qu'aux administrateurs. Vos prénom et nom enregistrés ne sont donc pas affichés ici. Saisissez-les pour mettre à jour votre profil.",
  Role: 'Rôle',
  'Change password': 'Changer le mot de passe',
  'Current password': 'Mot de passe actuel',
  'New password': 'Nouveau mot de passe',
  'Confirm new password': 'Confirmer le nouveau mot de passe',
  'Current password is required.': 'Le mot de passe actuel est obligatoire.',
  'The new password must be at least 12 characters long.':
    'Le nouveau mot de passe doit comporter au moins 12 caractères.',
  'The new password must contain a digit.':
    'Le nouveau mot de passe doit contenir un chiffre.',
  'The new password must contain a non-alphanumeric character.':
    'Le nouveau mot de passe doit contenir un caractère non alphanumérique.',
  'The new passwords do not match.':
    'Les nouveaux mots de passe ne correspondent pas.',
  'Profile updated.': 'Profil mis à jour.',
  'Save profile': 'Enregistrer le profil',
  'Changing the email updates your account, but your current session keeps the old value until you sign in again.':
    "Changer l'e-mail met à jour votre compte, mais la session actuelle garde l'ancienne valeur jusqu'à la prochaine connexion.",

  // Password reset
  'Forgot password?': 'Mot de passe oublié ?',
  'Forgot password': 'Mot de passe oublié',
  'Enter your email address and we will send you a link to choose a new password.':
    'Saisissez votre adresse e-mail et nous vous enverrons un lien pour choisir un nouveau mot de passe.',
  'Send reset link': 'Envoyer le lien',
  'Check your inbox and follow the link. The link works for 1 hour.':
    'Vérifiez votre boîte de réception et suivez le lien. Le lien est valable 1 heure.',
  'Back to sign in': 'Retour à la connexion',
  'Choose a new password': 'Choisir un nouveau mot de passe',
  'Enter your new password twice. The link works once and expires after 1 hour.':
    'Saisissez votre nouveau mot de passe deux fois. Le lien fonctionne une seule fois et expire après 1 heure.',
  'This reset link is invalid.':
    'Ce lien de réinitialisation est invalide.',
  'Request a new link': 'Demander un nouveau lien',
  'Save new password': 'Enregistrer le nouveau mot de passe',
  'Your password has been changed. Sign in with your new password.':
    'Votre mot de passe a été modifié. Connectez-vous avec votre nouveau mot de passe.',
  'Email is required.': 'L’adresse e-mail est obligatoire.',

  // Common actions
  Cancel: 'Annuler',
  Confirm: 'Confirmer',
  Save: 'Enregistrer',
  Delete: 'Supprimer',
  Close: 'Fermer',
  'Close dialog': 'Fermer la fenêtre',
  Name: 'Nom',
  'Name is required.': 'Le nom est obligatoire.',
  'Name must be 200 characters or fewer.': 'Le nom doit faire 200 caractères ou moins.',
  'Refresh': 'Actualiser',
  'Loading…': 'Chargement…',
  '{label} is required.': 'Le champ {label} est obligatoire.',
  '{label} must be 200 characters or fewer.': 'Le champ {label} doit faire 200 caractères ou moins.',
  'This page is restricted to {roles} accounts.':
    'Cette page est réservée aux comptes {roles}.',

  // Order statuses
  Pending: 'En attente',
  Preparing: 'En préparation',
  Ready: 'Prête',
  Completed: 'Terminée',
  Cancelled: 'Annulée',

  // Dashboard
  Welcome: 'Bienvenue',
  'Welcome, {name}': 'Bienvenue, {name}',
  'Your shift at a glance: what is waiting, what is ready, how fast the queue moves.':
    'Votre service en un coup d’œil : ce qui attend, ce qui est prêt, la vitesse de la file.',
  'Live service overview across every store in your workspace.':
    'Vue en direct du service dans tous les magasins de votre espace.',
  'Orders · {hours}h': 'Commandes · {hours} h',
  'Open now': 'En cours',
  'Queue is clear': 'La file est vide',
  'Oldest #{number} · {time}': 'Plus ancienne n° {number} · {time}',
  'Ready for pickup': 'Prêtes à retirer',
  'Nothing waiting on the counter': 'Rien à retirer au comptoir',
  'Waiting for the customer': 'En attente du client',
  'Last {hours} hours': '{hours} dernières heures',
  'Avg prep time': 'Temps de préparation moyen',
  '{time} average wait now': '{time} d’attente moyenne',
  'Order created → ready': 'Commande créée → prête',
  'No cancellations': 'Aucune annulation',
  '{percent}% of orders': '{percent} % des commandes',
  'Orders per hour': 'Commandes par heure',
  'Last 12 hours': '12 dernières heures',
  'Current hour highlighted by the last bar. Orders disappear after {hours}h, so this is the full history.':
    'La dernière barre montre l’heure en cours. Les commandes disparaissent après {hours} h : c’est donc tout l’historique.',
  'Status mix': 'Répartition des statuts',
  '{count} order(s) in the last {hours} hours.':
    '{count} commande(s) sur les {hours} dernières heures.',
  'Live queue': 'File en direct',
  'Open order pad': 'Ouvrir le pavé de commande',
  'Nothing in the queue': 'Rien dans la file',
  'New orders show up here within a few seconds.':
    'Les nouvelles commandes apparaissent ici en quelques secondes.',
  '#': 'N°',
  Store: 'Magasin',
  Status: 'Statut',
  'Taken by': 'Prise par',
  Waiting: 'Attente',
  'Your account': 'Votre compte',
  'Role: {role} · {email}': 'Rôle : {role} · {email}',
  '{count} store(s) assigned · {count2} staff on the team':
    '{count} magasin(s) attribué(s) · {count2} personnes dans l’équipe',
  'Profile settings': 'Réglages du profil',
  Plan: 'Offre',
  Stores: 'Magasins',
  'Trial ends': 'Fin de l’essai',
  'Staff assigned': 'Personnel affecté',
  'Not set up': 'Non configuré',
  'Create my business': 'Créer mon entreprise',
  'Store performance': 'Performance des magasins',
  Open: 'Ouvertes',
  'Avg prep': 'Prép. moy.',
  Staff: 'Personnel',
  Shortcuts: 'Raccourcis',
  'Order pad': 'Pavé de commande',
  'Admin: users': 'Admin : utilisateurs',
  'just now': 'à l’instant',

  // Orders page
  'Tap a free number in your range to take an order, then move it through the queue.':
    'Touchez un numéro libre de votre plage pour prendre une commande, puis faites-la avancer dans la file.',
  'Tap a free number between 101 and 130 to take an order, then move it through the queue.':
    'Touchez un numéro libre entre 101 et 130 pour prendre une commande, puis faites-la avancer dans la file.',
  'Create an order, show its QR to the customer and move it through the queue.':
    'Créez une commande, montrez son QR au client et faites-la avancer dans la file.',
  'You are not assigned to a store yet. Ask the owner to add you to one.':
    'Vous n’êtes encore affecté à aucun magasin. Demandez au propriétaire de vous en ajouter un.',
  'Orders need a store.': 'Les commandes ont besoin d’un magasin.',
  'Create a store': 'Créer un magasin',
  'first.': 'd’abord.',
  'Take an order': 'Prendre une commande',
  'New order': 'Nouvelle commande',
  'Just created': 'Créée à l’instant',
  'Orders at {store}': 'Commandes de {store}',
  'No orders for this store': 'Aucune commande pour ce magasin',
  'No active orders for this store': 'Aucune commande active pour ce magasin',
  'Only orders still in use are shown. Completed and cancelled orders leave the list right away.':
    'Seules les commandes en cours sont affichées. Les commandes terminées ou annulées disparaissent immédiatement de la liste.',
  'Orders created here stay in this list for 24 hours, then the API deletes them.':
    'Les commandes créées ici restent 24 heures dans cette liste, puis l’API les supprime.',
  Created: 'Créée',
  Actions: 'Actions',
  'Mark ready': 'Marquer prête',
  'Start preparing': 'Commencer la préparation',
  'Waiting time': 'Temps d’attente',
  'Waiting too long': 'Attente trop longue',
  'Kitchen': 'Cuisine',
  'Kitchen screen': 'Écran cuisine',
  'Customer screen': 'Écran client',
  'Orders being prepared': 'Commandes en préparation',
  'Show this screen on a TV or tablet above the counter. Customers see ready orders without tapping.':
    'Affichez cet écran sur une TV ou une tablette au-dessus du comptoir. Les clients voient les commandes prêtes sans rien toucher.',
  'Scan to open the customer screen.': 'Scannez pour ouvrir l’écran client.',
  'Open the customer screen': 'Ouvrir l’écran client',
  'Counter / table QR': 'QR comptoir / table',
  'Print': 'Imprimer',
  'Scan, then type your order number.': 'Scannez, puis saisissez votre numéro de commande.',
  'Scan, then type your order number to see where it is.':
    'Scannez, puis saisissez votre numéro de commande pour voir où elle en est.',
  'Put this QR on the counter or tables. One code works for every order.':
    'Placez ce QR sur le comptoir ou les tables. Un seul code fonctionne pour toutes les commandes.',
  'Select order #{number}': 'Sélectionner la commande n° {number}',
  '{count} order(s) selected.': '{count} commande(s) sélectionnée(s).',
  'Select Pending or Preparing orders to mark them ready together.':
    'Sélectionnez des commandes en attente ou en préparation pour les marquer prêtes ensemble.',
  'Mark {count} ready': 'Marquer {count} prêtes',
  '{count} order(s) marked ready.': '{count} commande(s) marquée(s) prête(s).',
  '{ready} marked ready, {failed} failed. {details}':
    '{ready} marquée(s) prête(s), {failed} en échec. {details}',
  QR: 'QR',

  // Order taking
  'Select a store.': 'Sélectionnez un magasin.',
  'Select an order number.': 'Sélectionnez un numéro de commande.',
  'No stores available': 'Aucun magasin disponible',
  'Order number': 'Numéro de commande',
  'Create order': 'Créer la commande',
  'All numbers in your range are in use. Complete, cancel or wait for an order to age out to free one.':
    'Tous les numéros de votre plage sont utilisés. Terminez, annulez ou attendez qu’une commande expire pour en libérer un.',
  'All 30 FastBip numbers (101–130) are in use for this store. Complete, cancel or wait for an order to age out to free one.':
    'Les 30 numéros sont utilisés pour ce magasin. Terminez, annulez ou attendez qu’une commande expire pour en libérer un.',
  'Order numbers {start} to {end}': 'Numéros de commande de {start} à {end}',
  'Order numbers': 'Numéros de commande',
  'Order numbers 101 to 130': 'Numéros de commande de 101 à 130',
  'Order number {number}': 'Numéro de commande {number}',
  'Order number {number} in use': 'Numéro de commande {number} utilisé',
  'Loading numbers…': 'Chargement des numéros…',
  'All numbers in your range are free at this store.': 'Tous les numéros de votre plage sont libres dans ce magasin.',
  'All numbers 101–130 are free at this store.': 'Tous les numéros de 101 à 130 sont libres dans ce magasin.',
  'Unavailable: {list}': 'Indisponibles : {list}',
  'Order #{number}': 'Commande n° {number}',
  'Customer link': 'Lien client',
  Copied: 'Copié',
  Copy: 'Copier',
  'Open the customer view': 'Ouvrir la vue client',
  'Link valid until': 'Lien valable jusqu’au',
  'Order #{number} QR code': 'QR de la commande n° {number}',
  'Order QR code': 'QR de la commande',
  'Customer tracking link': 'Lien de suivi client',
  'The QR stays available while the order is on the board.':
    'Le QR reste disponible tant que la commande est au tableau.',
  'This order was created before QR links were stored, so its QR cannot be shown again. Orders created from now on can be re-opened here at any time.':
    'Cette commande a été créée avant l’enregistrement des liens QR : son QR ne peut plus être affiché. Les commandes créées désormais peuvent être rouvertes ici à tout moment.',

  // Business page
  'Your workspace, its plan and every store your team works from.':
    'Votre espace, son offre et tous les magasins où travaille votre équipe.',
  'New store': 'Nouveau magasin',
  'Create your business': 'Créer votre entreprise',
  'Your account has no business yet. Creating one opens a trial workspace with a store you can start taking orders from.':
    'Votre compte n’a pas encore d’entreprise. En créer une ouvre un espace d’essai avec un magasin pour commencer à prendre des commandes.',
  'Business name': 'Nom de l’entreprise',
  'Create business': 'Créer l’entreprise',
  Members: 'Membres',
  'Renaming, deleting and assigning members is restricted to administrators.':
    'Renommer, supprimer et affecter des membres est réservé aux administrateurs.',
  'Stores belong to a business. Create your business above before adding stores.':
    'Les magasins appartiennent à une entreprise. Créez votre entreprise ci-dessus avant d’ajouter des magasins.',
  '{count} store': '{count} magasin',
  '{count} stores': '{count} magasins',
  'No stores yet': 'Aucun magasin pour l’instant',
  'Create your first store to start using FastBip.':
    'Créez votre premier magasin pour commencer à utiliser FastBip.',
  'Create store': 'Créer le magasin',
  'Open orders': 'Ouvrir les commandes',
  Employees: 'Employés',
  'Numbers {start}–{end}': 'Numéros {start}–{end}',
  'Store name': 'Nom du magasin',
  'Delete store': 'Supprimer le magasin',
  'Delete "{name}"? This cannot be undone.': 'Supprimer « {name} » ? Cette action est définitive.',
  'Delete this store?': 'Supprimer ce magasin ?',

  // Customer tracking page
  'FastBip order tracking': 'Suivi de commande FastBip',
  'Your order': 'Votre commande',
  'Current status': 'Statut actuel',
  'This order was cancelled. Please talk to the counter staff.':
    'Cette commande a été annulée. Parlez-en au personnel du comptoir.',
  'Order placed': 'Commande passée',
  'Being prepared': 'En préparation',
  Collected: 'Récupérée',
  'Link expires': 'Le lien expire',
  'This page refreshes automatically while your order is in progress.':
    'Cette page se met à jour automatiquement tant que votre commande est en cours.',
  'This tracking link works while the order is on the board.':
    'Ce lien de suivi fonctionne tant que la commande est au tableau.',

  // Permanent store QR page
  'Enter your order number': 'Saisissez votre numéro de commande',
  'Type the number on your receipt or order ticket, then tap “See my order”.':
    'Saisissez le numéro sur votre reçu ou votre ticket de commande, puis touchez « Voir ma commande ».',
  'See my order': 'Voir ma commande',
  'Enter a valid order number.': 'Saisissez un numéro de commande valide.',
  'Enter an order number between 101 and 130.': 'Saisissez un numéro de commande entre 101 et 130.',
  'Order #{number} is not live right now. Ask the counter staff if you are unsure.':
    'La commande n° {number} n’est pas en cours. Demandez au personnel du comptoir en cas de doute.',
  'Orders in progress': 'Commandes en cours',
  'No orders are in progress right now.': 'Aucune commande n’est en cours pour le moment.',
  'Your order number': 'Votre numéro de commande',
  'Scan the QR code at the counter to see your order.':
    'Scannez le code QR au comptoir pour voir votre commande.',
  'Order #{number} is ready': 'La commande n° {number} est prête',
  '{store} — your order is ready for pickup.': '{store} — votre commande est prête à retirer.',
  'Your order is ready for pickup.': 'Votre commande est prête à retirer.',

  // Customer notifications
  'Get notified when it is ready': 'Soyez prévenu quand c’est prêt',
  'We can send a notification to this device when your order is ready. No account needed.':
    'Nous pouvons envoyer une notification à cet appareil quand votre commande est prête. Aucun compte n’est nécessaire.',
  'On': 'Activé',
  'Turn off for this order': 'Désactiver pour cette commande',
  'Notify me': 'Prévenez-moi',
  'Notifications are off for this order.': 'Les notifications sont désactivées pour cette commande.',
  'Notifications are on for this order.': 'Les notifications sont activées pour cette commande.',
  'On iPhone and iPad, add FastBip to the Home Screen (Share → Add to Home Screen), open it from there, then enable notifications here.':
    'Sur iPhone et iPad, ajoutez FastBip à l’écran d’accueil (Partager → Sur l’écran d’accueil), ouvrez-le depuis l’icône, puis activez les notifications ici.',
  'This iPhone runs an iOS version without web push (iOS 16.4 or newer needed). This page still refreshes by itself every few seconds while it is open.':
    'Cet iPhone utilise une version d’iOS sans notifications web (iOS 16.4 ou plus requise). Cette page se met quand même à jour toutes les quelques secondes.',
  'This browser cannot show notifications. Open this link in Chrome or Safari.':
    'Ce navigateur ne peut pas afficher de notifications. Ouvrez ce lien dans Chrome ou Safari.',
  'Notifications are blocked for this site. Allow them in the browser settings for this page, then reload.':
    'Les notifications sont bloquées pour ce site. Autorisez-les dans les réglages du navigateur pour cette page, puis rechargez.',
  'Enter the employee email address.': 'Saisissez l’adresse e-mail de l’employé.',

  // Admin: users
  'All registered accounts, their role and their business.':
    'Tous les comptes enregistrés, leur rôle et leur entreprise.',
  'Search by name, email, ID or business': 'Rechercher par nom, e-mail, identifiant ou entreprise',
  'Search users': 'Rechercher des utilisateurs',
  Clear: 'Effacer',
  '{matched} of {total} users match “{query}”.':
    '{matched} utilisateurs sur {total} correspondent à « {query} ».',
  'No users': 'Aucun utilisateur',
  'No accounts have been registered yet.': 'Aucun compte n’a encore été enregistré.',
  'No matching users': 'Aucun utilisateur correspondant',
  'No account matches “{query}”.': 'Aucun compte ne correspond à « {query} ».',
  'Role for {name}': 'Rôle de {name}',
  Unknown: 'Inconnu',
  Deactivate: 'Désactiver',
  'Role updated.': 'Rôle mis à jour.',
  'User deleted.': 'Utilisateur supprimé.',
  'User deactivated.': 'Utilisateur désactivé.',
  'Delete user': 'Supprimer l’utilisateur',
  'Deactivate user': 'Désactiver l’utilisateur',
  'Permanently delete {name}? This cannot be undone.':
    'Supprimer définitivement {name} ? Cette action est définitive.',
  'Deactivate {name}? Their open sessions are closed, and they cannot sign in until you reactivate them.':
    'Désactiver {name} ? Ses sessions ouvertes sont fermées et il ne peut plus se connecter tant que vous ne le réactivez pas.',
  'New user': 'Nouvel utilisateur',
  'Create an account with a role and an optional business.':
    'Créez un compte avec un rôle et une entreprise facultative.',
  'Edit user': 'Modifier l’utilisateur',
  'Edit': 'Modifier',
  'Reactivate': 'Réactiver',
  'Reactivate user': 'Réactiver l’utilisateur',
  'Reactivate {name}? They can sign in again.': 'Réactiver {name} ? Il pourra se connecter de nouveau.',
  'Password must be at least 12 characters.': 'Le mot de passe doit contenir au moins 12 caractères.',
  'No business': 'Aucune entreprise',
  'Leave empty to keep the current password.': 'Laissez vide pour garder le mot de passe actuel.',
  'At least 12 characters with a digit, a capital letter and a symbol.':
    'Au moins 12 caractères avec un chiffre, une majuscule et un symbole.',
  'Give these to the user — the password is never shown again.':
    'Donnez ces informations à l’utilisateur : le mot de passe ne sera plus affiché.',
  'User created.': 'Utilisateur créé.',
  'User updated.': 'Utilisateur mis à jour.',
  'User reactivated.': 'Utilisateur réactivé.',
  'Active': 'Actif',
  'Inactive': 'Inactif',
  'User not created: role or business not found.':
    'Utilisateur non créé : rôle ou entreprise introuvable.',
  'User reactivated successfully.': 'Utilisateur réactivé.',
  'User reactivation failed.': 'La réactivation de l’utilisateur a échoué.',

  // Admin: tenants
  'Businesses, their members and their stores.': 'Les entreprises, leurs membres et leurs magasins.',
  'New tenant': 'Nouveau locataire',
  'No tenants': 'Aucun locataire',
  'Create a business to group users and stores.':
    'Créez une entreprise pour regrouper utilisateurs et magasins.',
  'Create tenant': 'Créer le locataire',
  '{count} member(s)': '{count} membre(s)',
  Assign: 'Affecter',
  'Assign user': 'Affecter un utilisateur',
  Rename: 'Renommer',
  'No users assigned.': 'Aucun utilisateur affecté.',
  Remove: 'Retirer',
  'Tenant name': 'Nom du locataire',
  'Rename tenant': 'Renommer le locataire',
  'Assign user to {tenant}': 'Affecter un utilisateur à {tenant}',
  'Stores for {tenant}': 'Magasins de {tenant}',
  'Use Employees to assign a user to a store. Staff only see the stores they are assigned to.':
    'Utilisez Employés pour affecter un utilisateur à un magasin. Le personnel ne voit que les magasins qui lui sont affectés.',
  'No stores in this workspace yet.':
    'Aucun magasin dans cet espace de travail pour l’instant.',
  'User to assign': 'Utilisateur à affecter',
  'Select a user…': 'Sélectionnez un utilisateur…',
  'Select a user first.': 'Sélectionnez d’abord un utilisateur.',
  'Every user already belongs to this tenant.': 'Tous les utilisateurs appartiennent déjà à ce locataire.',
  'The API assigns a user to one tenant; selecting a member of another tenant moves them.':
    'L’API affecte un utilisateur à un seul locataire : choisir un membre d’un autre locataire le déplace.',
  'Delete tenant': 'Supprimer le locataire',
  'Delete "{name}"? The API refuses while the tenant still has users or stores.':
    'Supprimer « {name} » ? L’API refuse tant que le locataire a des utilisateurs ou des magasins.',
  'Plan updated.': 'Offre mise à jour.',
  'Plan for {name}': 'Offre pour {name}',
  Trial: 'Essai',
  Starter: 'Starter',
  Pro: 'Pro',
  '{used} of {limit} stores': '{used} sur {limit} magasins',
  '{used} of {limit} employees': '{used} sur {limit} employés',

  // Store employees
  'Employees — {store}': 'Employés — {store}',
  'No employees yet. Create an account below and give the password to your employee.':
    'Aucun employé pour l’instant. Créez un compte ci-dessous et donnez le mot de passe à votre employé.',
  'Account created for {name}': 'Compte créé pour {name}',
  'Give these to your employee now — the password is never shown again. They sign in on the normal sign-in page and can change it from Profile.':
    'Donnez ces informations à votre employé maintenant : le mot de passe ne sera plus affiché. Il se connecte sur la page habituelle et peut le changer depuis son profil.',
  'Copy credentials': 'Copier les identifiants',
  'New account': 'Nouveau compte',
  'Existing account': 'Compte existant',
  'Temporary password (optional)': 'Mot de passe temporaire (facultatif)',
  'This is also the sign-in name you give your employee.':
    'C’est aussi l’identifiant de connexion que vous donnez à votre employé.',
  'Leave empty and FastBip generates a strong one. At least 12 characters with a digit and a symbol.':
    'Laissez vide et FastBip en génère un robuste. Au moins 12 caractères avec un chiffre et un symbole.',
  'Staff accounts are created inside your business with the Employee role, so they only see their store\'s order pad — never your business settings.':
    'Les comptes du personnel sont créés dans votre entreprise avec le rôle Employé : ils voient seulement le pavé de commande de leur magasin, jamais les réglages de l’entreprise.',
  'Add employee': 'Ajouter l’employé',
  'Link an account that already exists': 'Lier un compte existant',
  'Only for accounts created by an administrator. Accounts you create here use the New account tab.':
    'Seulement pour les comptes créés par un administrateur. Les comptes créés ici passent par l’onglet Nouveau compte.',

  // Notification status bar
  Alerts: 'Alertes',
  Browser: 'Navigateur',
  'Home Screen': 'Écran d’accueil',
  Permission: 'Autorisation',
  'This device': 'Cet appareil',
  Server: 'Serveur',
  'Alarm ready': 'Alarme prête',
  'iPhone and iPad only allow push from the Home Screen app: open FastBip from the icon on the Home Screen.':
    'L’iPhone et l’iPad n’autorisent les notifications que depuis l’application de l’écran d’accueil : ouvrez FastBip depuis son icône.',
  'iOS {version} has no web push. iOS 16.4 or newer is required.':
    'iOS {version} n’a pas de notifications web. iOS 16.4 ou plus est requis.',
  'This browser can receive push notifications.': 'Ce navigateur peut recevoir des notifications.',
  'Notifications are blocked for this site: allow them in the browser settings, then reload.':
    'Les notifications sont bloquées pour ce site : autorisez-les dans les réglages du navigateur, puis rechargez.',
  'The browser must be allowed to show notifications.':
    'Le navigateur doit être autorisé à afficher des notifications.',
  'This device is subscribed to this order.': 'Cet appareil est abonné à cette commande.',
  'This device has a push subscription for your account.':
    'Cet appareil a un abonnement aux notifications pour votre compte.',
  'The server can send a notification to this device.': 'Le serveur peut envoyer une notification à cet appareil.',
  '{count} device registered for your account.': '{count} appareil enregistré pour votre compte.',
  '{count} devices registered for your account.': '{count} appareils enregistrés pour votre compte.',
  'The server has no push keys yet, or no device is registered.':
    'Le serveur n’a pas encore de clés, ou aucun appareil n’est enregistré.',
  'No push support': 'Notifications non prises en charge',
  'iOS {version} too old': 'iOS {version} trop ancien',
  'Add to Home Screen': 'Ajouter à l’écran d’accueil',
  'Blocked in settings': 'Bloqué dans les réglages',
  'Server not ready': 'Serveur non prêt',
  'Enable notifications': 'Activer les notifications',
  'Notification status': 'État des notifications',

  // Push notifications card
  'Push notifications': 'Notifications push',
  'On this device': 'Sur cet appareil',
  Off: 'Désactivé',
  'Get an alert when an order is created or marked ready. Works on Android and desktop right away, and on iPhone once FastBip is added to the Home Screen (iOS 16.4+).':
    'Recevez une alerte quand une commande est créée ou prête. Fonctionne tout de suite sur Android et ordinateur, et sur iPhone dès que FastBip est ajouté à l’écran d’accueil (iOS 16.4+).',
  'Push supported': 'Notifications prises en charge',
  'No push API': 'Pas d’API de notifications',
  'Permission: {value}': 'Autorisation : {value}',
  'Server ready': 'Serveur prêt',
  'No VAPID keys': 'Pas de clés VAPID',
  '{count} device': '{count} appareil',
  '{count} devices': '{count} appareils',
  'Installed app': 'Application installée',
  'Browser tab': 'Onglet du navigateur',
  'Last delivered {time}': 'Dernière livraison {time}',
  'No delivery yet — send a test to check this device.':
    'Aucune livraison pour l’instant : envoyez un test pour vérifier cet appareil.',
  'Last delivery error: {error}': 'Dernière erreur de livraison : {error}',
  'Devices receiving alerts': 'Appareils qui reçoivent les alertes',
  'Removed automatically after {count} failed deliveries in a row.':
    'Retiré automatiquement après {count} échecs consécutifs de livraison.',
  Device: 'Appareil',
  'This account': 'Ce compte',
  'No alert delivered yet.': 'Aucune alerte livrée pour le moment.',
  'Failed {count} time(s)': 'Échec {count} fois',
  'Not receiving alerts': 'Ne reçoit pas les alertes',
  'Receiving alerts': 'Reçoit les alertes',
  'Recent failed deliveries': 'Échecs de livraison récents',
  'Gave up': 'Abandonné',
  Retrying: 'Nouvelle tentative',
  '{count} device not receiving alerts': '{count} appareil ne reçoit pas les alertes',
  '{count} devices not receiving alerts': '{count} appareils ne reçoivent pas les alertes',
  'Open Profile → Push notifications to see which device and why.':
    'Ouvrez Profil → Notifications push pour voir quel appareil et pourquoi.',
  'This browser does not support push notifications. Install FastBip or use Chrome, Edge, Firefox or Safari on a phone.':
    'Ce navigateur ne prend pas en charge les notifications push. Installez FastBip ou utilisez Chrome, Edge, Firefox ou Safari sur un téléphone.',
  'Send test notification': 'Envoyer une notification de test',
  'Disable on this device': 'Désactiver sur cet appareil',
  'Notifications enabled on this device.': 'Notifications activées sur cet appareil.',
  'Notifications disabled on this device.': 'Notifications désactivées sur cet appareil.',
  'Test notification sent to {count} device.': 'Notification de test envoyée à {count} appareil.',
  'Test notification sent to {count} devices.':
    'Notification de test envoyée à {count} appareils.',
  'No device accepted the notification. Re-enable notifications on the phone.':
    'Aucun appareil n’a accepté la notification. Réactivez les notifications sur le téléphone.',
  'What it looks like': 'Aperçu',
  'Android, iOS and desktop': 'Android, iOS et ordinateur',
  'Order #12 is ready': 'La commande n° 12 est prête',
  'Demo Bistro — order #12 is ready for pickup.': 'Demo Bistro — la commande n° 12 est prête à retirer.',
  'Track order': 'Suivre la commande',
  'Got it': 'Compris',
  'Push needs HTTPS (or localhost). Phones must reach the app over HTTPS, so use a tunnel or a deployed URL when testing on a real device. Signing out unsubscribes this device.':
    'Les notifications exigent HTTPS (ou localhost). Un téléphone doit joindre l’application en HTTPS : utilisez un tunnel ou une adresse déployée pour tester sur un vrai appareil. Se déconnecter désabonne cet appareil.',
  'This iPhone or iPad runs iOS {version}. Web push needs iOS 16.4 or newer (Settings → General → Software Update). Until then the order page still refreshes by itself every few seconds while it is open.':
    'Cet iPhone ou iPad utilise iOS {version}. Les notifications web demandent iOS 16.4 ou plus (Réglages → Général → Mise à jour logicielle). En attendant, la page de commande se met à jour toute seule toutes les quelques secondes.',
  'The API has no VAPID keys configured, so notifications cannot be enabled yet.':
    'L’API n’a pas de clés VAPID configurées : les notifications ne peuvent pas encore être activées.',
  'Notifications are blocked for this site. Allow them in the browser\'s site settings, then reload this page.':
    'Les notifications sont bloquées pour ce site. Autorisez-les dans les réglages du site du navigateur, puis rechargez cette page.',
  'On iPhone and iPad, push notifications only work from the installed app (iOS 16.4 or newer): open FastBip in Safari, tap Share → Add to Home Screen, then launch it from the Home Screen and enable notifications here.':
    'Sur iPhone et iPad, les notifications push ne fonctionnent que depuis l’application installée (iOS 16.4 ou plus) : ouvrez FastBip dans Safari, touchez Partager → Sur l’écran d’accueil, puis lancez-le depuis l’écran d’accueil et activez les notifications ici.',
  'On iPhone, sound needs Silent mode off and Sounds enabled in Settings → Notifications → FastBip.':
    'Sur iPhone, le son exige le mode Silencieux désactivé et Sons activé dans Réglages → Notifications → FastBip.',

  // iOS install sheet
  'Add FastBip to your Home Screen': 'Ajoutez FastBip à votre écran d’accueil',
  'iPhone and iPad can only send push notifications from the installed app. This takes two taps, and you only do it once.':
    'L’iPhone et l’iPad n’envoient des notifications que depuis l’application installée. Cela prend deux touches, une seule fois.',
  'Tap the Share button': 'Touchez le bouton Partager',
  Share: 'Partager',
  'It sits in the Safari toolbar, at the bottom of the screen (or next to the address bar on iPad).':
    'Il se trouve dans la barre de Safari, en bas de l’écran (ou à côté de la barre d’adresse sur iPad).',
  'Choose “Add to Home Screen”': 'Choisissez « Sur l’écran d’accueil »',
  'Scroll down the share menu until you see it, then tap “Add”.':
    'Faites défiler le menu de partage jusqu’à le voir, puis touchez « Ajouter ».',
  'If you do not see it, tap Edit Actions at the bottom of the list.':
    'Si vous ne le voyez pas, touchez Modifier les actions en bas de la liste.',
  'If you see “Open as Web App”, leave it on. When it is off, the icon opens a bookmark and cannot send notifications.':
    'Si vous voyez « Ouvrir comme app web », laissez-le activé. S’il est désactivé, l’icône ouvre un signet et ne peut pas envoyer de notifications.',
  'Open FastBip from the new icon': 'Ouvrez FastBip depuis la nouvelle icône',
  'Leave Safari, tap the FastBip icon on your Home Screen, and press {button} there. That is when iPhone lets the app ask for permission.':
    'Quittez Safari, touchez l’icône FastBip de votre écran d’accueil et appuyez sur {button}. C’est alors que l’iPhone autorise l’application à demander la permission.',
  'Already added the app?': 'Application déjà ajoutée ?',
  'Open it from the Home Screen icon rather than this Safari tab — notifications stay unavailable in the browser tab.':
    'Ouvrez-la depuis l’icône de l’écran d’accueil plutôt que depuis cet onglet Safari : les notifications restent indisponibles dans l’onglet.',
  'You are using {browser} on iPhone. Add FastBip from Safari so it can receive notifications.':
    'Vous utilisez {browser} sur iPhone. Ajoutez FastBip depuis Safari pour qu’il puisse recevoir des notifications.',
  'Copy link': 'Copier le lien',
  'Link copied': 'Lien copié',
  'Open the link in Safari (paste it into the address bar), then follow the steps below.':
    'Ouvrez le lien dans Safari (collez-le dans la barre d’adresse), puis suivez les étapes ci-dessous.',
  'It is the square with an arrow pointing up, at the bottom of the screen on iPhone. If you do not see it, tap ••• next to the address bar.':
    'C’est le carré avec une flèche vers le haut, en bas de l’écran sur iPhone. Si vous ne le voyez pas, touchez ••• à côté de la barre d’adresse.',

  // In-app alert
  'You have a new order update.': 'Vous avez une nouvelle mise à jour de commande.',
  'Sound repeats until you confirm': 'Le son se répète jusqu’à votre confirmation',
  Dismiss: 'Ignorer',
  '🔔 New notification': '🔔 Nouvelle notification',
  'New notification': 'Nouvelle notification',
  'Open alert': 'Ouvrir l’alerte',

  // Company logo
  'Company logo': 'Logo de l’entreprise',
  'Shown on the Home Screen icon and on order notifications. Use a square PNG or JPG image.':
    'Affiché sur l’icône de l’écran d’accueil et sur les notifications de commande. Utilisez une image carrée PNG ou JPG.',
  'Upload logo': 'Téléverser le logo',
  'Remove logo': 'Supprimer le logo',
  'Logo updated.': 'Logo mis à jour.',
  'Logo removed.': 'Logo supprimé.',
  'Use a PNG or JPG image under 8 MB.': 'Utilisez une image PNG ou JPG de moins de 8 Mo.',
  'Could not read the image.': 'Impossible de lire l’image.',
  'The logo must be a PNG image.': 'Le logo doit être une image PNG.',
  'The logo image is too large. Use an image under 1 MB.':
    'L’image du logo est trop grande. Utilisez une image de moins de 1 Mo.',

  // Manual order reminder
  'Send reminder': 'Envoyer un rappel',
  'Reminder sent to {count} device.': 'Rappel envoyé à {count} appareil.',
  'Reminder sent to {count} devices.': 'Rappel envoyé à {count} appareils.',
  'No customer device is subscribed to this order yet.':
    'Aucun appareil client n’est encore abonné à cette commande.',
  'Only a ready order can get a reminder.':
    'Seule une commande prête peut recevoir un rappel.',
  'This order has expired.': 'Cette commande a expiré.',

  // Customer follow buttons
  'Follow us': 'Suivez-nous',
  'Follow us on Instagram': 'Suivez-nous sur Instagram',
  'Visit our website': 'Visiter notre site',
  'Follow buttons': 'Boutons de suivi',
  'Shown on the customer order pages. Leave a field empty to hide its button.':
    'Affichés sur les pages de commande client. Laissez un champ vide pour masquer son bouton.',
  'Website link': 'Lien du site web',
  'Instagram link': 'Lien Instagram',
  'Save links': 'Enregistrer les liens',
  'Links': 'Liens',
  'Links for {tenant}': 'Liens pour {tenant}',
  'Links updated.': 'Liens mis à jour.',
  'Website link must be a valid http:// or https:// link under 300 characters.':
    'Le lien du site doit être une adresse http:// ou https:// valide de moins de 300 caractères.',
  'Instagram link must be a valid http:// or https:// link under 300 characters.':
    'Le lien Instagram doit être une adresse http:// ou https:// valide de moins de 300 caractères.',
}

const ar: Table = {
  // Shell and navigation
  'Order workspace': 'مساحة الطلبات',
  'Signed in as': 'مسجل الدخول باسم',
  'Signed in': 'مسجل الدخول',
  'No email on this session': 'لا يوجد بريد في هذه الجلسة',
  'Sign out': 'تسجيل الخروج',
  Workspace: 'مساحة العمل',
  Account: 'الحساب',
  Administration: 'الإدارة',
  Dashboard: 'لوحة التحكم',
  Orders: 'الطلبات',
  Business: 'المنشأة',
  Profile: 'الملف الشخصي',
  Users: 'المستخدمون',
  Tenants: 'المستأجرون',
  'Switch to light theme': 'التبديل إلى الوضع الفاتح',
  'Switch to dark theme': 'التبديل إلى الوضع الداكن',
  'Open navigation': 'فتح القائمة',
  'Close navigation': 'إغلاق القائمة',
  Navigation: 'القائمة',
  'Main': 'الرئيسية',
  Language: 'اللغة',
  Admin: 'مدير',
  Owner: 'مالك',
  Employee: 'موظف',
  Guest: 'زائر',

  // Access control
  'This page is restricted to administrators.': 'هذه الصفحة مخصصة للمديرين فقط.',
  'Stores and business settings are managed by the owner (or an administrator).':
    'يدير المالك (أو المدير) المتاجر وإعدادات المنشأة.',
  'Back to dashboard': 'العودة إلى لوحة التحكم',
  'Page not found': 'الصفحة غير موجودة',
  'The page you are looking for does not exist.': 'الصفحة التي تبحث عنها غير موجودة.',
  'An unexpected error occurred.': 'حدث خطأ غير متوقع.',

  // Auth
  'Sign in': 'تسجيل الدخول',
  'Open your workspace with your email or username.':
    'افتح مساحة عملك بالبريد الإلكتروني أو باسم المستخدم.',
  'No account yet?': 'ليس لديك حساب؟',
  'Create one': 'أنشئ حسابا',
  'Email or username': 'البريد الإلكتروني أو اسم المستخدم',
  Password: 'كلمة المرور',
  'Enter your email or username and your password.':
    'أدخل بريدك الإلكتروني أو اسم المستخدم وكلمة المرور.',
  'Demo workspace': 'مساحة تجريبية',
  'Fill demo credentials': 'تعبئة بيانات الدخول التجريبية',
  'Create your account': 'أنشئ حسابك',
  'New accounts start as the business owner. You can create your business after signing in.':
    'يبدأ كل حساب جديد كمالك المنشأة. يمكنك إنشاء منشأتك بعد تسجيل الدخول.',
  'Already registered?': 'لديك حساب بالفعل؟',
  'Registration successful.': 'تم التسجيل بنجاح.',
  'Sign in to continue.': 'سجل الدخول للمتابعة.',
  'Go to sign in': 'الذهاب إلى تسجيل الدخول',
  'Joining a team as an employee? Your manager creates your account and gives you the password — you do not need to sign up here.':
    'هل تنضم إلى فريق كموظف؟ ينشئ مديرك حسابك ويعطيك كلمة المرور، ولا تحتاج إلى التسجيل هنا.',
  'First name': 'الاسم الأول',
  'Last name': 'اسم العائلة',
  'Business name (optional)': 'اسم المنشأة (اختياري)',
  'Your workspace name. You can change it later.':
    'اسم مساحة عملك. يمكنك تغييره لاحقا.',
  Email: 'البريد الإلكتروني',
  Username: 'اسم المستخدم',
  'At least 12 characters, with a digit and a symbol.':
    '12 حرفا على الأقل، مع رقم ورمز.',
  'Confirm password': 'تأكيد كلمة المرور',
  'Create account': 'إنشاء الحساب',
  'First name is required.': 'الاسم الأول مطلوب.',
  'Last name is required.': 'اسم العائلة مطلوب.',
  'Enter a valid email address.': 'أدخل بريدا إلكترونيا صحيحا.',
  'The username must be at least 3 characters long.': 'اسم المستخدم يجب أن يكون 3 أحرف على الأقل.',
  'The password must be at least 12 characters long.':
    'كلمة المرور يجب أن تكون 12 حرفا على الأقل.',
  'The password must contain a digit.': 'كلمة المرور يجب أن تحتوي على رقم.',
  'The password must contain a non-alphanumeric character.':
    'كلمة المرور يجب أن تحتوي على رمز غير حرفي أو رقمي.',
  'The passwords do not match.': 'كلمتا المرور غير متطابقتين.',

  // Brand panel
  'Take the order, hand over a QR, let the phone do the calling.':
    'خذ الطلب، أعط رمز QR، ودع الهاتف ينادي.',
  'Number pad, live order board and customer QR in one screen.':
    'لوحة أرقام ولوحة طلبات مباشرة ورمز QR للعميل في شاشة واحدة.',
  'Customers follow their order without an account.':
    'يتابع العملاء طلبهم دون حساب.',
  'Stores and staff managed per business, from one login.':
    'المتاجر والموظفون تدار لكل منشأة من تسجيل دخول واحد.',
  'Restaurant order workspace': 'مساحة طلبات المطعم',

  // Profile
  'Your account details and password.': 'بيانات حسابك وكلمة المرور.',
  'The API only exposes stored profile details to administrators, so your saved first and last name are not shown here. Enter them to update your profile.':
    'لا تعرض الواجهة البرمجية بيانات الملف إلا للمديرين، لذلك لا يظهر اسمك المحفوظ هنا. أدخله لتحديث ملفك.',
  Role: 'الدور',
  'Change password': 'تغيير كلمة المرور',
  'Current password': 'كلمة المرور الحالية',
  'New password': 'كلمة المرور الجديدة',
  'Confirm new password': 'تأكيد كلمة المرور الجديدة',
  'Current password is required.': 'كلمة المرور الحالية مطلوبة.',
  'The new password must be at least 12 characters long.':
    'كلمة المرور الجديدة يجب أن تكون 12 حرفا على الأقل.',
  'The new password must contain a digit.': 'كلمة المرور الجديدة يجب أن تحتوي على رقم.',
  'The new password must contain a non-alphanumeric character.':
    'كلمة المرور الجديدة يجب أن تحتوي على رمز غير حرفي أو رقمي.',
  'The new passwords do not match.': 'كلمتا المرور الجديدتان غير متطابقتين.',
  'Profile updated.': 'تم تحديث الملف.',
  'Save profile': 'حفظ الملف',
  'Changing the email updates your account, but your current session keeps the old value until you sign in again.':
    'تغيير البريد يحدث حسابك، لكن الجلسة الحالية تحتفظ بالقيمة القديمة حتى تسجل الدخول مرة أخرى.',

  // Password reset
  'Forgot password?': 'نسيت كلمة المرور؟',
  'Forgot password': 'نسيت كلمة المرور',
  'Enter your email address and we will send you a link to choose a new password.':
    'أدخل بريدك الإلكتروني وسنرسل لك رابطًا لاختيار كلمة مرور جديدة.',
  'Send reset link': 'إرسال رابط إعادة التعيين',
  'Check your inbox and follow the link. The link works for 1 hour.':
    'تحقق من بريدك الإلكتروني واتبع الرابط. الرابط صالح لمدة ساعة واحدة.',
  'Back to sign in': 'العودة إلى تسجيل الدخول',
  'Choose a new password': 'اختر كلمة مرور جديدة',
  'Enter your new password twice. The link works once and expires after 1 hour.':
    'أدخل كلمة المرور الجديدة مرتين. يعمل الرابط مرة واحدة وينتهي بعد ساعة واحدة.',
  'This reset link is invalid.':
    'رابط إعادة التعيين غير صالح.',
  'Request a new link': 'طلب رابط جديد',
  'Save new password': 'حفظ كلمة المرور الجديدة',
  'Your password has been changed. Sign in with your new password.':
    'تم تغيير كلمة المرور. سجّل الدخول بكلمة المرور الجديدة.',
  'Email is required.': 'البريد الإلكتروني مطلوب.',

  // Common actions
  Cancel: 'إلغاء',
  Confirm: 'تأكيد',
  Save: 'حفظ',
  Delete: 'حذف',
  Close: 'إغلاق',
  'Close dialog': 'إغلاق النافذة',
  Name: 'الاسم',
  'Name is required.': 'الاسم مطلوب.',
  'Name must be 200 characters or fewer.': 'الاسم يجب أن يكون 200 حرف أو أقل.',
  Refresh: 'تحديث',
  'Loading…': 'جار التحميل…',
  '{label} is required.': 'حقل {label} مطلوب.',
  '{label} must be 200 characters or fewer.': 'حقل {label} يجب أن يكون 200 حرف أو أقل.',
  'This page is restricted to {roles} accounts.': 'هذه الصفحة مخصصة لحسابات {roles}.',

  // Order statuses
  Pending: 'قيد الانتظار',
  Preparing: 'قيد التحضير',
  Ready: 'جاهزة',
  Completed: 'مكتملة',
  Cancelled: 'ملغاة',

  // Dashboard
  Welcome: 'مرحبا',
  'Welcome, {name}': 'مرحبا، {name}',
  'Your shift at a glance: what is waiting, what is ready, how fast the queue moves.':
    'نظرة على دوامك: ما ينتظر، وما هو جاهز، وسرعة الطابور.',
  'Live service overview across every store in your workspace.':
    'نظرة مباشرة على الخدمة في كل متاجر مساحة عملك.',
  'Orders · {hours}h': 'الطلبات · {hours} س',
  'Open now': 'مفتوحة الآن',
  'Queue is clear': 'الطابور فارغ',
  'Oldest #{number} · {time}': 'الأقدم رقم {number} · {time}',
  'Ready for pickup': 'جاهزة للاستلام',
  'Nothing waiting on the counter': 'لا شيء ينتظر عند المنصة',
  'Waiting for the customer': 'في انتظار العميل',
  'Last {hours} hours': 'آخر {hours} ساعات',
  'Avg prep time': 'متوسط وقت التحضير',
  '{time} average wait now': '{time} متوسط الانتظار الآن',
  'Order created → ready': 'من إنشاء الطلب إلى الجاهزية',
  'No cancellations': 'لا إلغاءات',
  '{percent}% of orders': '{percent}% من الطلبات',
  'Orders per hour': 'الطلبات في الساعة',
  'Last 12 hours': 'آخر 12 ساعة',
  'Current hour highlighted by the last bar. Orders disappear after {hours}h, so this is the full history.':
    'العمود الأخير يظهر الساعة الحالية. تختفي الطلبات بعد {hours} س، لذا هذا هو السجل الكامل.',
  'Status mix': 'توزيع الحالات',
  '{count} order(s) in the last {hours} hours.': '{count} طلب في آخر {hours} ساعات.',
  'Live queue': 'الطابور المباشر',
  'Open order pad': 'فتح لوحة الطلبات',
  'Nothing in the queue': 'لا شيء في الطابور',
  'New orders show up here within a few seconds.': 'تظهر الطلبات الجديدة هنا في ثوان.',
  '#': 'رقم',
  Store: 'المتجر',
  Status: 'الحالة',
  'Taken by': 'أخذها',
  Waiting: 'الانتظار',
  'Your account': 'حسابك',
  'Role: {role} · {email}': 'الدور: {role} · {email}',
  '{count} store(s) assigned · {count2} staff on the team':
    '{count} متجر مسند · {count2} في الفريق',
  'Profile settings': 'إعدادات الملف',
  Plan: 'الخطة',
  Stores: 'المتاجر',
  'Trial ends': 'انتهاء التجربة',
  'Staff assigned': 'الموظفون المسندون',
  'Not set up': 'غير مهيأ',
  'Create my business': 'إنشاء منشأتي',
  'Store performance': 'أداء المتاجر',
  Open: 'مفتوحة',
  'Avg prep': 'متوسط التحضير',
  Staff: 'الموظفون',
  Shortcuts: 'اختصارات',
  'Order pad': 'لوحة الطلبات',
  'Admin: users': 'الإدارة: المستخدمون',
  'just now': 'الآن',

  // Orders page
  'Tap a free number in your range to take an order, then move it through the queue.':
    'اضغط رقما حرا في نطاقك لأخذ طلب، ثم حركه في الطابور.',
  'Tap a free number between 101 and 130 to take an order, then move it through the queue.':
    'اضغط رقما حرا بين 101 و130 لأخذ طلب، ثم حركه في الطابور.',
  'Create an order, show its QR to the customer and move it through the queue.':
    'أنشئ طلبا، اعرض رمز QR على العميل، وحرك الطلب في الطابور.',
  'You are not assigned to a store yet. Ask the owner to add you to one.':
    'لم يتم إسنادك إلى متجر بعد. اطلب من المالك إضافتك.',
  'Orders need a store.': 'تحتاج الطلبات إلى متجر.',
  'Create a store': 'إنشاء متجر',
  'first.': 'أولا.',
  'Take an order': 'أخذ طلب',
  'New order': 'طلب جديد',
  'Just created': 'أنشئ الآن',
  'Orders at {store}': 'طلبات {store}',
  'No orders for this store': 'لا طلبات لهذا المتجر',
  'No active orders for this store': 'لا طلبات نشطة لهذا المتجر',
  'Only orders still in use are shown. Completed and cancelled orders leave the list right away.':
    'تظهر فقط الطلبات الجارية. تختفي الطلبات المكتملة أو الملغاة من القائمة فورًا.',
  'Orders created here stay in this list for 24 hours, then the API deletes them.':
    'تبقى الطلبات المنشأة هنا 24 ساعة، ثم تحذفها الواجهة البرمجية.',
  Created: 'الإنشاء',
  Actions: 'الإجراءات',
  'Mark ready': 'تعيين كجاهزة',
  'Start preparing': 'ابدأ التحضير',
  'Waiting time': 'وقت الانتظار',
  'Waiting too long': 'الانتظار طويل جدا',
  'Kitchen': 'المطبخ',
  'Kitchen screen': 'شاشة المطبخ',
  'Customer screen': 'شاشة العميل',
  'Orders being prepared': 'طلبات قيد التحضير',
  'Show this screen on a TV or tablet above the counter. Customers see ready orders without tapping.':
    'اعرض هذه الشاشة على تلفاز أو جهاز لوحي فوق المنصة. يرى العملاء الطلبات الجاهزة دون لمس أي شيء.',
  'Scan to open the customer screen.': 'امسح الرمز لفتح شاشة العميل.',
  'Open the customer screen': 'فتح شاشة العميل',
  'Counter / table QR': 'رمز QR للمنصة / الطاولة',
  'Print': 'طباعة',
  'Scan, then type your order number.': 'امسح الرمز، ثم أدخل رقم طلبك.',
  'Scan, then type your order number to see where it is.':
    'امسح الرمز، ثم أدخل رقم طلبك لترى حالته.',
  'Put this QR on the counter or tables. One code works for every order.':
    'ضع رمز QR هذا على المنصة أو الطاولات. رمز واحد يكفي لكل الطلبات.',
  'Select order #{number}': 'تحديد الطلب رقم {number}',
  '{count} order(s) selected.': 'تم تحديد {count} طلب.',
  'Select Pending or Preparing orders to mark them ready together.':
    'حدد الطلبات قيد الانتظار أو قيد التحضير لتعيينها جاهزة معا.',
  'Mark {count} ready': 'تعيين {count} كجاهزة',
  '{count} order(s) marked ready.': 'تم تعيين {count} طلب كجاهز.',
  '{ready} marked ready, {failed} failed. {details}':
    'تم تعيين {ready} كجاهزة، وفشل {failed}. {details}',
  QR: 'QR',

  // Order taking
  'Select a store.': 'اختر متجرا.',
  'Select an order number.': 'اختر رقم طلب.',
  'No stores available': 'لا متاجر متاحة',
  'Order number': 'رقم الطلب',
  'Create order': 'إنشاء الطلب',
  'All numbers in your range are in use. Complete, cancel or wait for an order to age out to free one.':
    'كل الأرقام في نطاقك مستخدمة. أكمل أو ألغ طلبا أو انتظر انتهاء صلاحية طلب لتحرير رقم.',
  'All 30 FastBip numbers (101–130) are in use for this store. Complete, cancel or wait for an order to age out to free one.':
    'كل الأرقام الثلاثين مستخدمة في هذا المتجر. أكمل أو ألغ طلبا أو انتظر انتهاء صلاحية طلب لتحرير رقم.',
  'Order numbers {start} to {end}': 'أرقام الطلبات من {start} إلى {end}',
  'Order numbers': 'أرقام الطلبات',
  'Order numbers 101 to 130': 'أرقام الطلبات من 101 إلى 130',
  'Order number {number}': 'رقم الطلب {number}',
  'Order number {number} in use': 'رقم الطلب {number} مستخدم',
  'Loading numbers…': 'جار تحميل الأرقام…',
  'All numbers in your range are free at this store.': 'كل الأرقام في نطاقك حرة في هذا المتجر.',
  'All numbers 101–130 are free at this store.': 'كل الأرقام من 101 إلى 130 حرة في هذا المتجر.',
  'Unavailable: {list}': 'غير متاحة: {list}',
  'Order #{number}': 'الطلب رقم {number}',
  'Customer link': 'رابط العميل',
  Copied: 'تم النسخ',
  Copy: 'نسخ',
  'Open the customer view': 'فتح صفحة العميل',
  'Link valid until': 'الرابط صالح حتى',
  'Order #{number} QR code': 'رمز QR للطلب رقم {number}',
  'Order QR code': 'رمز QR للطلب',
  'Customer tracking link': 'رابط تتبع العميل',
  'The QR stays available while the order is on the board.':
    'يبقى رمز QR متاحا ما دام الطلب على اللوحة.',
  'This order was created before QR links were stored, so its QR cannot be shown again. Orders created from now on can be re-opened here at any time.':
    'أنشئ هذا الطلب قبل حفظ روابط QR، لذا لا يمكن عرض رمزه مرة أخرى. الطلبات الجديدة يمكن فتحها هنا في أي وقت.',

  // Business page
  'Your workspace, its plan and every store your team works from.':
    'مساحة عملك وخطتها وكل متجر يعمل فيه فريقك.',
  'New store': 'متجر جديد',
  'Create your business': 'أنشئ منشأتك',
  'Your account has no business yet. Creating one opens a trial workspace with a store you can start taking orders from.':
    'لا يوجد لمنشأتك حساب بعد. إنشاء منشأة يفتح مساحة تجريبية بمتجر لبدء أخذ الطلبات.',
  'Business name': 'اسم المنشأة',
  'Create business': 'إنشاء المنشأة',
  Members: 'الأعضاء',
  'Renaming, deleting and assigning members is restricted to administrators.':
    'إعادة التسمية والحذف وإسناد الأعضاء مخصصة للمديرين.',
  'Stores belong to a business. Create your business above before adding stores.':
    'المتاجر تتبع منشأة. أنشئ منشأتك أعلاه قبل إضافة المتاجر.',
  '{count} store': '{count} متجر',
  '{count} stores': '{count} متاجر',
  'No stores yet': 'لا متاجر بعد',
  'Create your first store to start using FastBip.': 'أنشئ متجرك الأول لبدء استخدام FastBip.',
  'Create store': 'إنشاء المتجر',
  'Open orders': 'فتح الطلبات',
  Employees: 'الموظفون',
  'Numbers {start}–{end}': 'الأرقام {start}–{end}',
  'Store name': 'اسم المتجر',
  'Delete store': 'حذف المتجر',
  'Delete "{name}"? This cannot be undone.': 'حذف "{name}"؟ لا يمكن التراجع.',
  'Delete this store?': 'حذف هذا المتجر؟',

  // Customer tracking page
  'FastBip order tracking': 'تتبع الطلب في FastBip',
  'Your order': 'طلبك',
  'Current status': 'الحالة الحالية',
  'This order was cancelled. Please talk to the counter staff.':
    'تم إلغاء هذا الطلب. يرجى التحدث مع موظفي المنصة.',
  'Order placed': 'تم تقديم الطلب',
  'Being prepared': 'قيد التحضير',
  Collected: 'تم الاستلام',
  'Link expires': 'ينتهي الرابط',
  'This page refreshes automatically while your order is in progress.':
    'تتحدث هذه الصفحة تلقائيا ما دام طلبك قيد التنفيذ.',
  'This tracking link works while the order is on the board.':
    'يعمل رابط التتبع هذا ما دام الطلب على اللوحة.',

  // Permanent store QR page
  'Enter your order number': 'أدخل رقم طلبك',
  'Type the number on your receipt or order ticket, then tap “See my order”.':
    'اكتب الرقم الموجود على إيصالك أو تذكرة طلبك، ثم اضغط «عرض طلبي».',
  'See my order': 'عرض طلبي',
  'Enter a valid order number.': 'أدخل رقم طلب صالحا.',
  'Enter an order number between 101 and 130.': 'أدخل رقم طلب بين 101 و130.',
  'Order #{number} is not live right now. Ask the counter staff if you are unsure.':
    'الطلب رقم {number} غير نشط حاليًا. اسأل موظفي المنصة إن لم تكن متأكدًا.',
  'Orders in progress': 'طلبات قيد التنفيذ',
  'No orders are in progress right now.': 'لا توجد طلبات قيد التنفيذ حاليًا.',
  'Your order number': 'رقم طلبك',
  'Scan the QR code at the counter to see your order.':
    'امسح رمز QR عند المنصة لترى طلبك.',
  'Order #{number} is ready': 'الطلب رقم {number} جاهز',
  '{store} — your order is ready for pickup.': '{store} — طلبك جاهز للاستلام.',
  'Your order is ready for pickup.': 'طلبك جاهز للاستلام.',

  // Customer notifications
  'Get notified when it is ready': 'احصل على إشعار عندما يصبح جاهزا',
  'We can send a notification to this device when your order is ready. No account needed.':
    'يمكننا إرسال إشعار إلى هذا الجهاز عندما يصبح طلبك جاهزا. لا حاجة إلى حساب.',
  'On': 'مفعل',
  'Turn off for this order': 'إيقاف لهذا الطلب',
  'Notify me': 'أبلغني',
  'Notifications are off for this order.': 'الإشعارات موقوفة لهذا الطلب.',
  'Notifications are on for this order.': 'الإشعارات مفعلة لهذا الطلب.',
  'On iPhone and iPad, add FastBip to the Home Screen (Share → Add to Home Screen), open it from there, then enable notifications here.':
    'على iPhone وiPad، أضف FastBip إلى الشاشة الرئيسية (مشاركة ← إضافة إلى الشاشة الرئيسية)، وافتحه من الأيقونة، ثم فعل الإشعارات هنا.',
  'This iPhone runs an iOS version without web push (iOS 16.4 or newer needed). This page still refreshes by itself every few seconds while it is open.':
    'هذا الجهاز يستخدم إصدار iOS بدون إشعارات الويب (يلزم iOS 16.4 أو أحدث). تبقى الصفحة تتحدث تلقائيا كل بضع ثوان.',
  'This browser cannot show notifications. Open this link in Chrome or Safari.':
    'هذا المتصفح لا يمكنه عرض الإشعارات. افتح الرابط في Chrome أو Safari.',
  'Notifications are blocked for this site. Allow them in the browser settings for this page, then reload.':
    'الإشعارات محظورة لهذا الموقع. اسمح بها في إعدادات المتصفح لهذه الصفحة ثم أعد التحميل.',
  'Enter the employee email address.': 'أدخل البريد الإلكتروني للموظف.',

  // Admin: users
  'All registered accounts, their role and their business.':
    'كل الحسابات المسجلة وأدوارها ومنشآتها.',
  'Search by name, email, ID or business': 'ابحث بالاسم أو البريد أو المعرف أو المنشأة',
  'Search users': 'البحث عن مستخدمين',
  Clear: 'مسح',
  '{matched} of {total} users match “{query}”.': '{matched} من {total} مستخدم يطابق «{query}».',
  'No users': 'لا مستخدمين',
  'No accounts have been registered yet.': 'لم يتم تسجيل أي حساب بعد.',
  'No matching users': 'لا مستخدمين مطابقين',
  'No account matches “{query}”.': 'لا حساب يطابق «{query}».',
  'Role for {name}': 'دور {name}',
  Unknown: 'غير معروف',
  Deactivate: 'تعطيل',
  'Role updated.': 'تم تحديث الدور.',
  'New user': 'مستخدم جديد',
  'Create an account with a role and an optional business.':
    'أنشئ حسابًا مع دور ونشاط تجاري اختياري.',
  'Edit user': 'تعديل المستخدم',
  'Edit': 'تعديل',
  'Reactivate': 'إعادة التفعيل',
  'Reactivate user': 'إعادة تفعيل المستخدم',
  'Reactivate {name}? They can sign in again.': 'إعادة تفعيل {name}؟ سيتمكن من تسجيل الدخول مرة أخرى.',
  'Password must be at least 12 characters.': 'يجب أن تتكون كلمة المرور من 12 حرفًا على الأقل.',
  'No business': 'بدون نشاط تجاري',
  'Leave empty to keep the current password.': 'اتركه فارغًا للاحتفاظ بكلمة المرور الحالية.',
  'At least 12 characters with a digit, a capital letter and a symbol.':
    '12 حرفًا على الأقل مع رقم وحرف كبير ورمز.',
  'Give these to the user — the password is never shown again.':
    'أعطِ هذه المعلومات للمستخدم — لن تظهر كلمة المرور مرة أخرى.',
  'User created.': 'تم إنشاء المستخدم.',
  'User updated.': 'تم تحديث المستخدم.',
  'User reactivated.': 'تمت إعادة تفعيل المستخدم.',
  'Active': 'نشط',
  'Inactive': 'غير نشط',
  'Deactivate {name}? Their open sessions are closed, and they cannot sign in until you reactivate them.':
    'تعطيل {name}؟ ستُغلق جلساته المفتوحة ولن يتمكن من تسجيل الدخول حتى تعيد تفعيله.',
  'User deleted.': 'تم حذف المستخدم.',
  'User deactivated.': 'تم تعطيل المستخدم.',
  'Delete user': 'حذف المستخدم',
  'Deactivate user': 'تعطيل المستخدم',
  'Permanently delete {name}? This cannot be undone.':
    'حذف {name} نهائيا؟ لا يمكن التراجع.',

  // Admin: tenants
  'Businesses, their members and their stores.': 'المنشآت وأعضاؤها ومتاجرها.',
  'New tenant': 'مستأجر جديد',
  'No tenants': 'لا مستأجرين',
  'Create a business to group users and stores.': 'أنشئ منشأة لتجميع المستخدمين والمتاجر.',
  'Create tenant': 'إنشاء المستأجر',
  '{count} member(s)': '{count} عضو',
  Assign: 'إسناد',
  'Assign user': 'إسناد مستخدم',
  Rename: 'إعادة تسمية',
  'No users assigned.': 'لا مستخدمين مسندين.',
  Remove: 'إزالة',
  'Tenant name': 'اسم المستأجر',
  'Rename tenant': 'إعادة تسمية المستأجر',
  'Assign user to {tenant}': 'إسناد مستخدم إلى {tenant}',
  'Stores for {tenant}': 'متاجر {tenant}',
  'Use Employees to assign a user to a store. Staff only see the stores they are assigned to.':
    'استخدم الموظفون لإسناد مستخدم إلى متجر. يرى الموظفون فقط المتاجر المسندة إليهم.',
  'No stores in this workspace yet.': 'لا متاجر في مساحة العمل هذه بعد.',
  'User to assign': 'المستخدم المراد إسناده',
  'Select a user…': 'اختر مستخدما…',
  'Select a user first.': 'اختر مستخدما أولا.',
  'Every user already belongs to this tenant.': 'كل المستخدمين ينتمون إلى هذا المستأجر بالفعل.',
  'The API assigns a user to one tenant; selecting a member of another tenant moves them.':
    'تسند الواجهة المستخدم إلى مستأجر واحد؛ اختيار عضو من مستأجر آخر ينقله.',
  'Delete tenant': 'حذف المستأجر',
  'Delete "{name}"? The API refuses while the tenant still has users or stores.':
    'حذف "{name}"؟ ترفض الواجهة ما دام للمستأجر مستخدمون أو متاجر.',
  'Plan updated.': 'تم تحديث الخطة.',
  'Plan for {name}': 'الخطة لـ {name}',
  Trial: 'تجربة',
  Starter: 'أساسية',
  Pro: 'احترافية',
  '{used} of {limit} stores': '{used} من {limit} متاجر',
  '{used} of {limit} employees': '{used} من {limit} موظفين',

  // Store employees
  'Employees — {store}': 'الموظفون — {store}',
  'No employees yet. Create an account below and give the password to your employee.':
    'لا موظفين بعد. أنشئ حسابا أدناه وأعط كلمة المرور لموظفك.',
  'Account created for {name}': 'تم إنشاء حساب لـ {name}',
  'Give these to your employee now — the password is never shown again. They sign in on the normal sign-in page and can change it from Profile.':
    'أعط هذه البيانات لموظفك الآن، فلن تظهر كلمة المرور مرة أخرى. يسجل الدخول من صفحة الدخول المعتادة ويمكنه تغييرها من الملف الشخصي.',
  'Copy credentials': 'نسخ بيانات الدخول',
  'New account': 'حساب جديد',
  'Existing account': 'حساب موجود',
  'Temporary password (optional)': 'كلمة مرور مؤقتة (اختياري)',
  'This is also the sign-in name you give your employee.':
    'هذا أيضا اسم الدخول الذي تعطيه لموظفك.',
  'Leave empty and FastBip generates a strong one. At least 12 characters with a digit and a symbol.':
    'اتركه فارغا ليولد FastBip كلمة قوية. 12 حرفا على الأقل مع رقم ورمز.',
  'Staff accounts are created inside your business with the Employee role, so they only see their store\'s order pad — never your business settings.':
    'تنشأ حسابات الموظفين داخل منشأتك بدور موظف، لذا يرون لوحة طلبات متجرهم فقط ولا إعدادات المنشأة.',
  'Add employee': 'إضافة الموظف',
  'Link an account that already exists': 'ربط حساب موجود',
  'Only for accounts created by an administrator. Accounts you create here use the New account tab.':
    'فقط للحسابات التي أنشأها المدير. الحسابات التي تنشئها هنا تستخدم تبويب الحساب الجديد.',

  // Notification status bar
  Alerts: 'التنبيهات',
  Browser: 'المتصفح',
  'Home Screen': 'الشاشة الرئيسية',
  Permission: 'الصلاحية',
  'This device': 'هذا الجهاز',
  Server: 'الخادم',
  'Alarm ready': 'التنبيه جاهز',
  'iPhone and iPad only allow push from the Home Screen app: open FastBip from the icon on the Home Screen.':
    'يسمح iPhone وiPad بالإشعارات من تطبيق الشاشة الرئيسية فقط: افتح FastBip من الأيقونة على الشاشة الرئيسية.',
  'iOS {version} has no web push. iOS 16.4 or newer is required.':
    'iOS {version} لا يدعم إشعارات الويب. يلزم iOS 16.4 أو أحدث.',
  'This browser can receive push notifications.': 'هذا المتصفح يمكنه تلقي الإشعارات.',
  'Notifications are blocked for this site: allow them in the browser settings, then reload.':
    'الإشعارات محظورة لهذا الموقع: اسمح بها في إعدادات المتصفح ثم أعد التحميل.',
  'The browser must be allowed to show notifications.': 'يجب السماح للمتصفح بعرض الإشعارات.',
  'This device is subscribed to this order.': 'هذا الجهاز مشترك في هذا الطلب.',
  'This device has a push subscription for your account.':
    'هذا الجهاز لديه اشتراك إشعارات لحسابك.',
  'The server can send a notification to this device.': 'يمكن للخادم إرسال إشعار إلى هذا الجهاز.',
  '{count} device registered for your account.': '{count} جهاز مسجل لحسابك.',
  '{count} devices registered for your account.': '{count} أجهزة مسجلة لحسابك.',
  'The server has no push keys yet, or no device is registered.':
    'لا توجد مفاتيح على الخادم بعد، أو لا جهاز مسجل.',
  'No push support': 'الإشعارات غير مدعومة',
  'iOS {version} too old': 'iOS {version} قديم جدا',
  'Add to Home Screen': 'إضافة إلى الشاشة الرئيسية',
  'Blocked in settings': 'محظور في الإعدادات',
  'Server not ready': 'الخادم غير جاهز',
  'Enable notifications': 'تفعيل الإشعارات',
  'Notification status': 'حالة الإشعارات',

  // Push notifications card
  'Push notifications': 'الإشعارات',
  'On this device': 'على هذا الجهاز',
  Off: 'متوقف',
  'Get an alert when an order is created or marked ready. Works on Android and desktop right away, and on iPhone once FastBip is added to the Home Screen (iOS 16.4+).':
    'احصل على تنبيه عند إنشاء طلب أو تعيينه جاهزا. يعمل على Android والحاسوب مباشرة، وعلى iPhone بعد إضافة FastBip إلى الشاشة الرئيسية (iOS 16.4+).',
  'Push supported': 'الإشعارات مدعومة',
  'No push API': 'لا واجهة إشعارات',
  'Permission: {value}': 'الصلاحية: {value}',
  'Server ready': 'الخادم جاهز',
  'No VAPID keys': 'لا مفاتيح VAPID',
  '{count} device': '{count} جهاز',
  '{count} devices': '{count} أجهزة',
  'Installed app': 'تطبيق مثبت',
  'Browser tab': 'تبويب المتصفح',
  'Last delivered {time}': 'آخر إرسال {time}',
  'No delivery yet — send a test to check this device.':
    'لم يتم الإرسال بعد. أرسل اختبارا للتحقق من هذا الجهاز.',
  'Last delivery error: {error}': 'آخر خطأ في الإرسال: {error}',
  'Devices receiving alerts': 'الأجهزة التي تستقبل التنبيهات',
  'Removed automatically after {count} failed deliveries in a row.':
    'يُزال تلقائيًا بعد {count} محاولات تسليم فاشلة متتالية.',
  Device: 'جهاز',
  'This account': 'هذا الحساب',
  'No alert delivered yet.': 'لم يتم تسليم أي تنبيه بعد.',
  'Failed {count} time(s)': 'فشل {count} مرة',
  'Not receiving alerts': 'لا يستقبل التنبيهات',
  'Receiving alerts': 'يستقبل التنبيهات',
  'Recent failed deliveries': 'عمليات التسليم الفاشلة الأخيرة',
  'Gave up': 'تم التخلي عن الإرسال',
  Retrying: 'إعادة المحاولة',
  '{count} device not receiving alerts': '{count} جهاز لا يستقبل التنبيهات',
  '{count} devices not receiving alerts': '{count} أجهزة لا تستقبل التنبيهات',
  'Open Profile → Push notifications to see which device and why.':
    'افتح الملف الشخصي ← الإشعارات لمعرفة الجهاز والسبب.',
  'This browser does not support push notifications. Install FastBip or use Chrome, Edge, Firefox or Safari on a phone.':
    'هذا المتصفح لا يدعم الإشعارات. ثبّت FastBip أو استخدم Chrome أو Edge أو Firefox أو Safari على الهاتف.',
  'Send test notification': 'إرسال إشعار تجريبي',
  'Disable on this device': 'إيقاف على هذا الجهاز',
  'Notifications enabled on this device.': 'تم تفعيل الإشعارات على هذا الجهاز.',
  'Notifications disabled on this device.': 'تم إيقاف الإشعارات على هذا الجهاز.',
  'Test notification sent to {count} device.': 'أرسل إشعار تجريبي إلى {count} جهاز.',
  'Test notification sent to {count} devices.': 'أرسل إشعار تجريبي إلى {count} أجهزة.',
  'No device accepted the notification. Re-enable notifications on the phone.':
    'لم يقبل أي جهاز الإشعار. أعد تفعيل الإشعارات على الهاتف.',
  'What it looks like': 'شكل الإشعار',
  'Android, iOS and desktop': 'Android وiOS والحاسوب',
  'Order #12 is ready': 'الطلب رقم 12 جاهز',
  'Demo Bistro — order #12 is ready for pickup.': 'Demo Bistro — الطلب رقم 12 جاهز للاستلام.',
  'Track order': 'تتبع الطلب',
  'Got it': 'فهمت',
  'Push needs HTTPS (or localhost). Phones must reach the app over HTTPS, so use a tunnel or a deployed URL when testing on a real device. Signing out unsubscribes this device.':
    'تحتاج الإشعارات إلى HTTPS (أو localhost). يجب أن يصل الهاتف إلى التطبيق عبر HTTPS، لذا استخدم نفقا أو رابطا منشورا للاختبار على جهاز حقيقي. تسجيل الخروج يلغي اشتراك هذا الجهاز.',
  'This iPhone or iPad runs iOS {version}. Web push needs iOS 16.4 or newer (Settings → General → Software Update). Until then the order page still refreshes by itself every few seconds while it is open.':
    'هذا الجهاز يستخدم iOS {version}. تحتاج الإشعارات iOS 16.4 أو أحدث (الإعدادات ← عام ← تحديث البرنامج). حتى ذلك الحين تتحدث صفحة الطلب تلقائيا كل بضع ثوان.',
  'The API has no VAPID keys configured, so notifications cannot be enabled yet.':
    'لا توجد مفاتيح VAPID في الواجهة، لذا لا يمكن تفعيل الإشعارات بعد.',
  'Notifications are blocked for this site. Allow them in the browser\'s site settings, then reload this page.':
    'الإشعارات محظورة لهذا الموقع. اسمح بها في إعدادات الموقع بالمتصفح ثم أعد تحميل الصفحة.',
  'On iPhone and iPad, push notifications only work from the installed app (iOS 16.4 or newer): open FastBip in Safari, tap Share → Add to Home Screen, then launch it from the Home Screen and enable notifications here.':
    'على iPhone وiPad تعمل الإشعارات من التطبيق المثبت فقط (iOS 16.4 أو أحدث): افتح FastBip في Safari، اضغط مشاركة ← إضافة إلى الشاشة الرئيسية، ثم شغله من الشاشة الرئيسية وفعل الإشعارات هنا.',
  'On iPhone, sound needs Silent mode off and Sounds enabled in Settings → Notifications → FastBip.':
    'على iPhone، يحتاج الصوت إلى إيقاف الوضع الصامت وتفعيل الأصوات في الإعدادات ← الإشعارات ← FastBip.',

  // iOS install sheet
  'Add FastBip to your Home Screen': 'أضف FastBip إلى شاشتك الرئيسية',
  'iPhone and iPad can only send push notifications from the installed app. This takes two taps, and you only do it once.':
    'يرسل iPhone وiPad الإشعارات من التطبيق المثبت فقط. هذا يحتاج نقرتين، ومرة واحدة فقط.',
  'Tap the Share button': 'اضغط زر المشاركة',
  Share: 'مشاركة',
  'It sits in the Safari toolbar, at the bottom of the screen (or next to the address bar on iPad).':
    'يوجد في شريط Safari أسفل الشاشة (أو بجانب شريط العنوان على iPad).',
  'Choose “Add to Home Screen”': 'اختر «إضافة إلى الشاشة الرئيسية»',
  'Scroll down the share menu until you see it, then tap “Add”.':
    'مرر قائمة المشاركة حتى تجده، ثم اضغط «إضافة».',
  'If you do not see it, tap Edit Actions at the bottom of the list.':
    'إذا لم تجده، اضغط تعديل الإجراءات أسفل القائمة.',
  'If you see “Open as Web App”, leave it on. When it is off, the icon opens a bookmark and cannot send notifications.':
    'إذا ظهر «فتح كتطبيق ويب»، فاتركه مفعّلًا. عند إيقافه تفتح الأيقونة إشارة مرجعية ولا ترسل إشعارات.',
  'Open FastBip from the new icon': 'افتح FastBip من الأيقونة الجديدة',
  'Leave Safari, tap the FastBip icon on your Home Screen, and press {button} there. That is when iPhone lets the app ask for permission.':
    'اخرج من Safari، اضغط أيقونة FastBip على الشاشة الرئيسية، ثم اضغط {button}. عندها يسمح iPhone للتطبيق بطلب الصلاحية.',
  'Already added the app?': 'أضفت التطبيق بالفعل؟',
  'Open it from the Home Screen icon rather than this Safari tab — notifications stay unavailable in the browser tab.':
    'افتحه من أيقونة الشاشة الرئيسية وليس من تبويب Safari، فالإشعارات تبقى غير متاحة في التبويب.',
  'You are using {browser} on iPhone. Add FastBip from Safari so it can receive notifications.':
    'أنت تستخدم {browser} على iPhone. أضف FastBip من Safari حتى يتمكن من استلام الإشعارات.',
  'Copy link': 'نسخ الرابط',
  'Link copied': 'تم نسخ الرابط',
  'Open the link in Safari (paste it into the address bar), then follow the steps below.':
    'افتح الرابط في Safari (الصقه في شريط العنوان)، ثم اتبع الخطوات أدناه.',
  'It is the square with an arrow pointing up, at the bottom of the screen on iPhone. If you do not see it, tap ••• next to the address bar.':
    'هو المربع الذي بداخله سهم للأعلى، أسفل الشاشة على iPhone. إذا لم تجده، اضغط ••• بجانب شريط العنوان.',

  // In-app alert
  'You have a new order update.': 'لديك تحديث جديد للطلب.',
  'Sound repeats until you confirm': 'يتكرر الصوت حتى تؤكد',
  Dismiss: 'تجاهل',
  '🔔 New notification': '🔔 إشعار جديد',
  'New notification': 'إشعار جديد',
  'Open alert': 'فتح التنبيه',

  // Company logo
  'Company logo': 'شعار الشركة',
  'Shown on the Home Screen icon and on order notifications. Use a square PNG or JPG image.':
    'يظهر على أيقونة الشاشة الرئيسية وعلى إشعارات الطلبات. استخدم صورة مربعة بصيغة PNG أو JPG.',
  'Upload logo': 'رفع الشعار',
  'Remove logo': 'إزالة الشعار',
  'Logo updated.': 'تم تحديث الشعار.',
  'Logo removed.': 'تمت إزالة الشعار.',
  'Use a PNG or JPG image under 8 MB.': 'استخدم صورة PNG أو JPG أصغر من 8 ميغابايت.',
  'Could not read the image.': 'تعذرت قراءة الصورة.',
  'The logo must be a PNG image.': 'يجب أن يكون الشعار صورة PNG.',
  'The logo image is too large. Use an image under 1 MB.':
    'صورة الشعار كبيرة جدًا. استخدم صورة أصغر من 1 ميغابايت.',

  // Manual order reminder
  'Send reminder': 'إرسال تذكير',
  'Reminder sent to {count} device.': 'تم إرسال التذكير إلى {count} جهاز.',
  'Reminder sent to {count} devices.': 'تم إرسال التذكير إلى {count} أجهزة.',
  'No customer device is subscribed to this order yet.':
    'لا يوجد جهاز عميل مشترك في هذا الطلب بعد.',
  'Only a ready order can get a reminder.': 'يمكن إرسال التذكير فقط لطلب جاهز.',
  'This order has expired.': 'انتهت صلاحية هذا الطلب.',

  // Customer follow buttons
  'Follow us': 'تابعونا',
  'Follow us on Instagram': 'تابعونا على إنستغرام',
  'Visit our website': 'زيارة موقعنا',
  'Follow buttons': 'أزرار المتابعة',
  'Shown on the customer order pages. Leave a field empty to hide its button.':
    'تظهر في صفحات طلب العميل. اترك الحقل فارغًا لإخفاء زرّه.',
  'Website link': 'رابط الموقع',
  'Instagram link': 'رابط إنستغرام',
  'Save links': 'حفظ الروابط',
  'Links': 'الروابط',
  'Links for {tenant}': 'روابط {tenant}',
  'Links updated.': 'تم تحديث الروابط.',
  'Website link must be a valid http:// or https:// link under 300 characters.':
    'يجب أن يكون رابط الموقع عنوان http:// أو https:// صالحًا وأقل من 300 حرف.',
  'Instagram link must be a valid http:// or https:// link under 300 characters.':
    'يجب أن يكون رابط إنستغرام عنوان http:// أو https:// صالحًا وأقل من 300 حرف.',
}

// ── Server and API text ────────────────────────────────────────────
// The API answers in English. These tables translate its error and success
// messages at display time, so a French or Arabic user never sees raw English.
// Kept separate from the UI tables so a shared key can never be a duplicate.

const LANGUAGE_STORAGE_KEY = 'fastbip-language'

/** Language saved by the picker; used outside React (API client). */
export function storedLanguage(): Language {
  try {
    const stored = window.localStorage.getItem(LANGUAGE_STORAGE_KEY)
    if (stored === 'en' || stored === 'fr' || stored === 'ar') return stored
  } catch {
    // Storage can be blocked; keep English.
  }
  return 'en'
}

const serverFr: Table = {
  // Auth
  'Email or username is required.': 'L’e-mail ou le nom d’utilisateur est obligatoire.',
  'Provide only one identifier.': 'Fournissez un seul identifiant.',
  'Invalid credentials.': 'Identifiants invalides.',
  'This account has been banned.': 'Ce compte a été banni.',
  'A workspace with that name already exists. Choose another business name.':
    'Un espace de travail porte déjà ce nom. Choisissez un autre nom d’entreprise.',
  'Refresh token is invalid or expired. Sign in again.':
    'Le jeton de renouvellement est invalide ou expiré. Reconnectez-vous.',
  'Registration successful.': 'Inscription réussie.',
  'Logged out successfully.': 'Déconnexion réussie.',
  'Incorrect password.': 'Mot de passe incorrect.',
  'Invalid token.': 'Jeton invalide.',
  'Email is required.': 'L’adresse e-mail est obligatoire.',
  'Enter a valid email address.': 'Saisissez une adresse e-mail valide.',
  'Reset link token is required.': 'Le jeton du lien de réinitialisation est obligatoire.',
  'New password is required.': 'Le nouveau mot de passe est obligatoire.',
  'If an account exists for that email, a reset link has been sent.':
    'Si un compte existe pour cette adresse e-mail, un lien de réinitialisation a été envoyé.',
  'Password has been reset. Sign in with your new password.':
    'Le mot de passe a été réinitialisé. Connectez-vous avec votre nouveau mot de passe.',
  'Email sending is not configured on the server.':
    'L’envoi d’e-mails n’est pas configuré sur le serveur.',
  'This reset link is invalid or has expired. Request a new one.':
    'Ce lien de réinitialisation est invalide ou a expiré. Demandez-en un nouveau.',
  'A user with this login already exists.': 'Un utilisateur avec cet identifiant existe déjà.',
  'Passwords must have at least one non alphanumeric character.':
    'Le mot de passe doit contenir au moins un caractère spécial.',
  "Passwords must have at least one digit ('0'-'9').":
    'Le mot de passe doit contenir au moins un chiffre (0-9).',
  "Passwords must have at least one uppercase ('A'-'Z').":
    'Le mot de passe doit contenir au moins une majuscule (A-Z).',
  "Passwords must have at least one lowercase ('a'-'z').":
    'Le mot de passe doit contenir au moins une minuscule (a-z).',

  // Admin and account management
  'User not found.': 'Utilisateur introuvable.',
  'Profile update failed.': 'La mise à jour du profil a échoué.',
  'Password changed successfully.': 'Mot de passe modifié.',
  'Password change failed.': 'Le changement de mot de passe a échoué.',
  'User deactivated successfully.': 'Utilisateur désactivé.',
  'User deactivation failed.': 'La désactivation de l’utilisateur a échoué.',
  'User deleted successfully.': 'Utilisateur supprimé.',
  'User not found or deletion failed.': 'Utilisateur introuvable ou suppression impossible.',
  'User or role not found.': 'Utilisateur ou rôle introuvable.',
  'User not created: role or business not found.':
    'Utilisateur non créé : rôle ou entreprise introuvable.',
  'User reactivated successfully.': 'Utilisateur réactivé.',
  'User reactivation failed.': 'La réactivation de l’utilisateur a échoué.',
  'User role changed successfully.': 'Rôle modifié.',
  'Role change failed.': 'Le changement de rôle a échoué.',
  'Tenant or user not found.': 'Espace de travail ou utilisateur introuvable.',
  'User not in this tenant.': 'Cet utilisateur n’appartient pas à cet espace de travail.',
  'User not found or already assigned to a tenant.':
    'Utilisateur introuvable ou déjà rattaché à un espace de travail.',
  'Tenant not found or still has users/stores.':
    'Espace de travail introuvable ou contient encore des utilisateurs/magasins.',
  'Tenant not found.': 'Espace de travail introuvable.',

  // Stores and orders
  'You must belong to a tenant before creating stores.':
    'Vous devez appartenir à un espace de travail avant de créer des magasins.',
  'storeId is required.': 'L’identifiant du magasin est obligatoire.',
  'Store not found.': 'Magasin introuvable.',
  'Order not found.': 'Commande introuvable.',
  'Order not found or expired.': 'Commande introuvable ou expirée.',
  'Order number must be a whole number between 101 and 130.':
    'Le numéro de commande doit être un entier entre 101 et 130.',
  'Order number is not in an active staff range for this store.':
    'Le numéro de commande n’est pas dans une plage du personnel de ce magasin.',
  'This store has no free order number range. Remove an employee or upgrade the plan.':
    'Ce magasin n’a plus de plage de numéros libre. Retirez un employé ou passez à une offre supérieure.',
  'This workspace is suspended. Restore the subscription to take new orders.':
    'Cet espace de travail est suspendu. Rétablissez l’abonnement pour prendre de nouvelles commandes.',
  'This workspace is suspended. Restore the subscription to keep making changes.':
    'Cet espace de travail est suspendu. Rétablissez l’abonnement pour continuer à faire des modifications.',
  'That order number was just taken. Pick another one.':
    'Ce numéro de commande vient d’être pris. Choisissez-en un autre.',
  'First and last name are required to create an employee account.':
    'Le prénom et le nom sont obligatoires pour créer un compte employé.',
  'An account already uses that email address. Link the existing account instead.':
    'Un compte utilise déjà cette adresse e-mail. Associez plutôt le compte existant.',
  'No registered account uses that email address.':
    'Aucun compte enregistré n’utilise cette adresse e-mail.',
  'That account belongs to another business.': 'Ce compte appartient à une autre entreprise.',
  'That account is already an employee of this store.':
    'Ce compte est déjà employé de ce magasin.',
  'Your account has no workspace.': 'Votre compte n’a pas d’espace de travail.',
  'An unexpected error occurred. Try again or contact support.':
    'Une erreur inattendue est survenue. Réessayez ou contactez le support.',
  'Too many requests. Wait a minute and try again.':
    'Trop de requêtes. Patientez une minute puis réessayez.',

  // Push notifications
  'Push notifications are not configured on the server.':
    'Les notifications push ne sont pas configurées sur le serveur.',
  'The push subscription endpoint or encryption keys are invalid.':
    'L’adresse d’abonnement push ou les clés de chiffrement sont invalides.',
  'You will be notified when this order is ready.':
    'Vous serez averti quand cette commande sera prête.',
  'This device will not be notified about this order.':
    'Cet appareil ne sera plus averti pour cette commande.',
  'Notifications enabled on this device.': 'Notifications activées sur cet appareil.',
  'Notifications disabled on this device.': 'Notifications désactivées sur cet appareil.',

  // Client-side messages
  'You are not signed in.': 'Vous n’êtes pas connecté.',
  'You are not signed in or your session has expired.':
    'Vous n’êtes pas connecté ou votre session a expiré.',
  'You do not have permission to perform this action.':
    'Vous n’avez pas la permission de faire cette action.',
  'The requested resource was not found.': 'La ressource demandée est introuvable.',
  'The request was rejected by the API.': 'La requête a été refusée par l’API.',
  'The request conflicts with the current server state.':
    'La requête est en conflit avec l’état actuel du serveur.',
  'The API encountered an unexpected error.': 'L’API a rencontré une erreur inattendue.',
  'Something went wrong.': 'Une erreur est survenue.',
  'The API returned a token that could not be read.':
    'L’API a renvoyé un jeton illisible.',
  'This browser does not support service workers.':
    'Ce navigateur ne prend pas en charge les service workers.',
  'This browser does not support push notifications.':
    'Ce navigateur ne prend pas en charge les notifications push.',
  'On iPhone and iPad, add FastBip to the Home Screen first (Share → Add to Home Screen), open it from there, then enable notifications.':
    'Sur iPhone et iPad, ajoutez d’abord FastBip à l’écran d’accueil (Partager → Sur l’écran d’accueil), ouvrez-le depuis cet écran, puis activez les notifications.',
  'Notification permission was not granted.':
    'La permission de notification n’a pas été accordée.',
}

const serverAr: Table = {
  // Auth
  'Email or username is required.': 'البريد الإلكتروني أو اسم المستخدم مطلوب.',
  'Provide only one identifier.': 'قدّم معرّفًا واحدًا فقط.',
  'Invalid credentials.': 'بيانات الدخول غير صحيحة.',
  'This account has been banned.': 'تم حظر هذا الحساب.',
  'A workspace with that name already exists. Choose another business name.':
    'توجد بالفعل مساحة عمل بهذا الاسم. اختر اسم نشاط تجاري آخر.',
  'Refresh token is invalid or expired. Sign in again.':
    'رمز التجديد غير صالح أو منتهي الصلاحية. سجّل الدخول مرة أخرى.',
  'Registration successful.': 'تم إنشاء الحساب بنجاح.',
  'Logged out successfully.': 'تم تسجيل الخروج بنجاح.',
  'Incorrect password.': 'كلمة المرور غير صحيحة.',
  'Invalid token.': 'رمز غير صالح.',
  'Email is required.': 'البريد الإلكتروني مطلوب.',
  'Enter a valid email address.': 'أدخل بريدًا إلكترونيًا صالحًا.',
  'Reset link token is required.': 'رمز رابط إعادة التعيين مطلوب.',
  'New password is required.': 'كلمة المرور الجديدة مطلوبة.',
  'If an account exists for that email, a reset link has been sent.':
    'إذا كان هناك حساب بهذا البريد الإلكتروني، فقد تم إرسال رابط إعادة التعيين.',
  'Password has been reset. Sign in with your new password.':
    'تمت إعادة تعيين كلمة المرور. سجّل الدخول بكلمة المرور الجديدة.',
  'Email sending is not configured on the server.':
    'إرسال البريد الإلكتروني غير مهيأ على الخادم.',
  'This reset link is invalid or has expired. Request a new one.':
    'رابط إعادة التعيين غير صالح أو منتهي الصلاحية. اطلب رابطًا جديدًا.',
  'A user with this login already exists.': 'يوجد مستخدم بهذا المعرّف بالفعل.',
  'Passwords must have at least one non alphanumeric character.':
    'يجب أن تحتوي كلمة المرور على حرف خاص واحد على الأقل.',
  "Passwords must have at least one digit ('0'-'9').":
    'يجب أن تحتوي كلمة المرور على رقم واحد على الأقل (0-9).',
  "Passwords must have at least one uppercase ('A'-'Z').":
    'يجب أن تحتوي كلمة المرور على حرف كبير واحد على الأقل (A-Z).',
  "Passwords must have at least one lowercase ('a'-'z').":
    'يجب أن تحتوي كلمة المرور على حرف صغير واحد على الأقل (a-z).',

  // Admin and account management
  'User not found.': 'المستخدم غير موجود.',
  'Profile update failed.': 'تعذر تحديث الملف الشخصي.',
  'Password changed successfully.': 'تم تغيير كلمة المرور.',
  'Password change failed.': 'تعذر تغيير كلمة المرور.',
  'User deactivated successfully.': 'تم تعطيل المستخدم.',
  'User deactivation failed.': 'تعذر تعطيل المستخدم.',
  'User deleted successfully.': 'تم حذف المستخدم.',
  'User not found or deletion failed.': 'المستخدم غير موجود أو تعذر الحذف.',
  'User or role not found.': 'المستخدم أو الدور غير موجود.',
  'User not created: role or business not found.': 'لم يتم إنشاء المستخدم: الدور أو النشاط التجاري غير موجود.',
  'User reactivated successfully.': 'تمت إعادة تفعيل المستخدم.',
  'User reactivation failed.': 'تعذر إعادة تفعيل المستخدم.',
  'User role changed successfully.': 'تم تغيير الدور.',
  'Role change failed.': 'تعذر تغيير الدور.',
  'Tenant or user not found.': 'مساحة العمل أو المستخدم غير موجود.',
  'User not in this tenant.': 'هذا المستخدم ليس في مساحة العمل هذه.',
  'User not found or already assigned to a tenant.':
    'المستخدم غير موجود أو مرتبط بالفعل بمساحة عمل.',
  'Tenant not found or still has users/stores.':
    'مساحة العمل غير موجودة أو لا تزال تحتوي على مستخدمين أو متاجر.',
  'Tenant not found.': 'مساحة العمل غير موجودة.',

  // Stores and orders
  'You must belong to a tenant before creating stores.':
    'يجب أن تنتمي إلى مساحة عمل قبل إنشاء المتاجر.',
  'storeId is required.': 'معرّف المتجر مطلوب.',
  'Store not found.': 'المتجر غير موجود.',
  'Order not found.': 'الطلب غير موجود.',
  'Order not found or expired.': 'الطلب غير موجود أو منتهي الصلاحية.',
  'Order number must be a whole number between 101 and 130.':
    'يجب أن يكون رقم الطلب عددًا صحيحًا بين 101 و130.',
  'Order number is not in an active staff range for this store.':
    'رقم الطلب ليس ضمن نطاق الموظفين النشط لهذا المتجر.',
  'This store has no free order number range. Remove an employee or upgrade the plan.':
    'لا يوجد نطاق أرقام حر لهذا المتجر. احذف موظفا أو قم بترقية الخطة.',
  'This workspace is suspended. Restore the subscription to take new orders.':
    'مساحة العمل هذه موقوفة. استرجع الاشتراك لاستلام طلبات جديدة.',
  'This workspace is suspended. Restore the subscription to keep making changes.':
    'مساحة العمل هذه موقوفة. استرجع الاشتراك لمتابعة التعديلات.',
  'That order number was just taken. Pick another one.':
    'تم أخذ رقم الطلب هذا للتو. اختر رقمًا آخر.',
  'First and last name are required to create an employee account.':
    'الاسم الأول واسم العائلة مطلوبان لإنشاء حساب موظف.',
  'An account already uses that email address. Link the existing account instead.':
    'يوجد حساب يستخدم هذا البريد بالفعل. اربط الحساب الموجود بدلًا من ذلك.',
  'No registered account uses that email address.':
    'لا يوجد حساب مسجل بهذا البريد الإلكتروني.',
  'That account belongs to another business.': 'هذا الحساب يتبع نشاطًا تجاريًا آخر.',
  'That account is already an employee of this store.':
    'هذا الحساب موظف بالفعل في هذا المتجر.',
  'Your account has no workspace.': 'حسابك ليس لديه مساحة عمل.',
  'An unexpected error occurred. Try again or contact support.':
    'حدث خطأ غير متوقع. أعد المحاولة أو تواصل مع الدعم.',
  'Too many requests. Wait a minute and try again.':
    'طلبات كثيرة جدًا. انتظر دقيقة ثم أعد المحاولة.',

  // Push notifications
  'Push notifications are not configured on the server.':
    'الإشعارات غير مهيأة على الخادم.',
  'The push subscription endpoint or encryption keys are invalid.':
    'رابط اشتراك الإشعارات أو مفاتيح التشفير غير صالحة.',
  'You will be notified when this order is ready.':
    'سيتم إعلامك عندما يصبح هذا الطلب جاهزًا.',
  'This device will not be notified about this order.':
    'لن يتم إعلام هذا الجهاز عن هذا الطلب.',
  'Notifications enabled on this device.': 'تم تفعيل الإشعارات على هذا الجهاز.',
  'Notifications disabled on this device.': 'تم إيقاف الإشعارات على هذا الجهاز.',

  // Client-side messages
  'You are not signed in.': 'أنت غير مسجل الدخول.',
  'You are not signed in or your session has expired.':
    'أنت غير مسجل الدخول أو انتهت صلاحية الجلسة.',
  'You do not have permission to perform this action.':
    'ليس لديك صلاحية للقيام بهذا الإجراء.',
  'The requested resource was not found.': 'العنصر المطلوب غير موجود.',
  'The request was rejected by the API.': 'رفض الخادم الطلب.',
  'The request conflicts with the current server state.':
    'يتعارض الطلب مع الحالة الحالية للخادم.',
  'The API encountered an unexpected error.': 'واجه الخادم خطأ غير متوقع.',
  'Something went wrong.': 'حدث خطأ ما.',
  'The API returned a token that could not be read.':
    'أعاد الخادم رمزًا تعذرت قراءته.',
  'This browser does not support service workers.':
    'هذا المتصفح لا يدعم service workers.',
  'This browser does not support push notifications.':
    'هذا المتصفح لا يدعم الإشعارات.',
  'On iPhone and iPad, add FastBip to the Home Screen first (Share → Add to Home Screen), open it from there, then enable notifications.':
    'على iPhone وiPad، أضف FastBip إلى الشاشة الرئيسية أولًا (مشاركة ← إضافة إلى الشاشة الرئيسية)، وافتحه من هناك ثم فعّل الإشعارات.',
  'Notification permission was not granted.': 'لم يتم منح صلاحية الإشعارات.',
}

interface ServerPattern {
  pattern: RegExp
  fr: (match: RegExpExecArray, tr: (key: string) => string) => string
  ar: (match: RegExpExecArray, tr: (key: string) => string) => string
}

// Server messages that carry a value (a number, plan or status).
const SERVER_PATTERNS: ServerPattern[] = [
  {
    pattern: /^Order number must be between (\d+) and (\d+)\.$/,
    fr: (m) => `Le numéro de commande doit être entre ${m[1]} et ${m[2]}.`,
    ar: (m) => `يجب أن يكون رقم الطلب بين ${m[1]} و${m[2]}.`,
  },
  {
    pattern: /^Order number must be a whole number between (\d+) and (\d+)\.$/,
    fr: (m) => `Le numéro de commande doit être un entier entre ${m[1]} et ${m[2]}.`,
    ar: (m) => `يجب أن يكون رقم الطلب عددًا صحيحًا بين ${m[1]} و${m[2]}.`,
  },
  {
    pattern: /^Order number (\d+) is already in use at this store\.$/,
    fr: (m) => `Le numéro de commande ${m[1]} est déjà utilisé dans ce magasin.`,
    ar: (m) => `رقم الطلب ${m[1]} مستخدم بالفعل في هذا المتجر.`,
  },
  {
    pattern: /^Order #(\d+) is (\w+) and cannot be marked (\w+)\.$/,
    fr: (m, tr) =>
      `La commande n° ${m[1]} est ${tr(m[2]).toLowerCase()} et ne peut pas passer à « ${tr(m[3]).toLowerCase()} ».`,
    ar: (m, tr) =>
      `الطلب رقم ${m[1]} حالته ${tr(m[2])} ولا يمكن تغييرها إلى ${tr(m[3])}.`,
  },
  {
    pattern: /^Unknown plan\. Use Trial, Starter or Pro\.$/,
    fr: () => 'Offre inconnue. Utilisez Trial, Starter ou Pro.',
    ar: () => 'خطة غير معروفة. استخدم Trial أو Starter أو Pro.',
  },
  {
    pattern: /^The (\w+) plan allows (\d+) store\(s\)\. Upgrade the plan to add more\.$/,
    fr: (m) =>
      `L’offre ${m[1]} permet ${m[2]} magasin(s). Passez à une offre supérieure pour en ajouter.`,
    ar: (m) =>
      `خطة ${m[1]} تسمح بعدد ${m[2]} من المتاجر. قم بترقية الخطة لإضافة المزيد.`,
  },
  {
    pattern: /^The (\w+) plan allows (\d+) employee\(s\)\. Remove someone or upgrade the plan\.$/,
    fr: (m) =>
      `L’offre ${m[1]} permet ${m[2]} employé(s). Retirez une personne ou passez à une offre supérieure.`,
    ar: (m) =>
      `خطة ${m[1]} تسمح بعدد ${m[2]} من الموظفين. احذف شخصًا أو قم بترقية الخطة.`,
  },
  {
    pattern: /^Passwords must be at least (\d+) characters\.$/,
    fr: (m) => `Le mot de passe doit contenir au moins ${m[1]} caractères.`,
    ar: (m) => `يجب أن تتكون كلمة المرور من ${m[1]} حرفًا على الأقل.`,
  },
  {
    pattern: /^Passwords must use at least (\d+) different characters\.$/,
    fr: (m) => `Le mot de passe doit utiliser au moins ${m[1]} caractères différents.`,
    ar: (m) => `يجب أن تستخدم كلمة المرور ${m[1]} أحرف مختلفة على الأقل.`,
  },
  {
    pattern: /^Email '(.+)' is already taken\.$/,
    fr: (m) => `L’adresse e-mail « ${m[1]} » est déjà utilisée.`,
    ar: (m) => `البريد الإلكتروني «${m[1]}» مستخدم بالفعل.`,
  },
  {
    pattern: /^Email '(.+)' is invalid\.$/,
    fr: (m) => `L’adresse e-mail « ${m[1]} » n’est pas valide.`,
    ar: (m) => `البريد الإلكتروني «${m[1]}» غير صالح.`,
  },
  {
    pattern: /^(?:Username|User name) '(.+)' is already taken\.$/,
    fr: (m) => `Le nom d’utilisateur « ${m[1]} » est déjà utilisé.`,
    ar: (m) => `اسم المستخدم «${m[1]}» مستخدم بالفعل.`,
  },
  {
    pattern: /^Username '(.+)' is invalid.*$/,
    fr: (m) => `Le nom d’utilisateur « ${m[1]} » n’est pas valide.`,
    ar: (m) => `اسم المستخدم «${m[1]}» غير صالح.`,
  },
  {
    pattern: /^Request failed with status (\d+)\.$/,
    fr: (m) => `La requête a échoué (statut ${m[1]}).`,
    ar: (m) => `فشل الطلب (الحالة ${m[1]}).`,
  },
  {
    pattern: /^Cannot reach the API at (.+)\. Make sure the backend is running\.$/,
    fr: (m) => `Impossible de joindre l’API à ${m[1]}. Vérifiez que le serveur est démarré.`,
    ar: (m) => `تعذر الوصول إلى الخادم على ${m[1]}. تأكد من تشغيل الخادم.`,
  },
  {
    pattern: /^Order #(\d+) is ready$/,
    fr: (m) => `Commande n° ${m[1]} prête`,
    ar: (m) => `الطلب رقم ${m[1]} جاهز`,
  },
  {
    pattern: /^New order #(\d+)$/,
    fr: (m) => `Nouvelle commande n° ${m[1]}`,
    ar: (m) => `طلب جديد رقم ${m[1]}`,
  },
  {
    pattern: /^Gave up after (\d+) attempt\(s\)\.$/,
    fr: (m) => `Abandonné après ${m[1]} tentative(s).`,
    ar: (m) => `تم التخلي بعد ${m[1]} محاولة.`,
  },
  {
    pattern: /^Attempt (\d+) failed: (\d+) device\(s\) rejected\.$/,
    fr: (m) => `Tentative ${m[1]} échouée : ${m[2]} appareil(s) refusé(s).`,
    ar: (m) => `فشلت المحاولة ${m[1]}: رفض ${m[2]} جهاز.`,
  },
]

/**
 * Translate text produced by the API or by the client services. Unknown text is
 * returned unchanged, so new server messages stay readable until translated.
 */
export function translateServerMessage(language: Language, raw: string): string {
  if (language === 'en' || !raw) return raw

  // ASP.NET ArgumentException appends " (Parameter 'dto')" to the message.
  const text = raw.replace(/\s*\(Parameter '[^']*'\)\s*$/, '').trim()
  const ui = TABLES[language]
  const server = language === 'fr' ? serverFr : serverAr

  const exact = server[text] ?? ui[text]
  if (exact) return exact

  for (const entry of SERVER_PATTERNS) {
    const match = entry.pattern.exec(text)
    if (match) return entry[language](match, (key) => ui[key] ?? key)
  }

  return raw
}

/** Convenience for text shown outside React: uses the saved language. */
export function localizeServerText(raw: string): string {
  return translateServerMessage(storedLanguage(), raw)
}

const TABLES: Record<Exclude<Language, 'en'>, Table> = { fr, ar }

export function translate(
  language: Language,
  key: string,
  vars?: Record<string, string | number>,
): string {
  const table = language === 'en' ? null : TABLES[language]
  let text = table?.[key] ?? key

  if (vars) {
    for (const [name, value] of Object.entries(vars)) {
      text = text.split(`{${name}}`).join(String(value))
    }
  }

  return text
}

#!/bin/sh
# Whether each pull request that lists PKForge Console in a store or app list is merged yet (needs gh, signed in).
#   sh switch2/toolchain/listings.sh
for pr in HerXayah/brewstore-repo#19 yyoossk/kaihen-installer#5 ouncebrew/hblist#21; do
    gh pr view "${pr#*#}" --repo "${pr%#*}" --json state,mergedAt,reviews,comments --jq \
        "\"$pr: \(.state | ascii_downcase)\(if .mergedAt then \", merged \(.mergedAt[0:10])\" else \"\" end), \(.reviews | length) reviews, \(.comments | length) comments\"" \
        2>/dev/null || echo "$pr: could not be read (is gh signed in?)"
done
